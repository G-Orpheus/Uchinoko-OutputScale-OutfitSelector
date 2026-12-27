-- Generated outfit and head allowlists precede this file. Only use the
-- viewport's first local player. No controller enumeration or network calls.
local helpers = require("UEHelpers")
local state, reported = nil, {}
local function logOnce(key, message)
    if not reported[key] then
        reported[key] = true
        print("[UchinokoLocal] " .. message .. "\n")
    end
end

local function valid(o)
    return o and o:IsValid()
end

local function same(a, b)
    return valid(a) and valid(b) and a:GetAddress() == b:GetAddress()
end

local function pathOf(o)
    if valid(o) then return o:GetFullName():match(" (/Game/[^ ]+)$") end
end

local function typed(o, class)
    local t = StaticFindObject(class)
    return valid(o) and valid(t) and o:IsA(t)
end

local function ownedBody()
    local view = helpers.GetGameViewportClient()
    if not valid(view) or not valid(view:GetWorld()) then return end
    local controller = helpers.GetGameplayStatics():GetPlayerController(view, 0)
    if not valid(controller) or not controller:IsLocalPlayerController()
        or not typed(controller.Player, "/Script/Engine.LocalPlayer") then return end
    local pawn = controller:K2_GetPawn()
    if not typed(pawn, "/Script/Pal.PalPlayerCharacter")
        or not pawn:IsLocallyControlled() or not same(pawn:GetController(), controller)
        or not same(pawn:GetWorld(), view:GetWorld()) then return end
    local body = pawn.Mesh
    if valid(body) and same(body:GetOwner(), pawn) then return pawn, body end
end

-- Same package/object FName convention as UE4SS BPModLoaderMod on UE 5.1.
local function asset(path, class)
    local object = StaticFindObject(path)
    if not valid(object) then
        local package, name = path:match("^(.+)%.([^%.]+)$")
        local registry = StaticFindObject("/Script/AssetRegistry.Default__AssetRegistryHelpers")
        if valid(registry) then
            object = registry:GetAsset({
                PackageName = helpers.FindOrAddFName(package),
                AssetName = helpers.FindOrAddFName(name)
            })
        end
    end
    if pathOf(object) == path and typed(object, class) then return object end
    logOnce(path, "Asset not available: " .. path)
end

local function components(pawn, body)
    local class = StaticFindObject("/Script/Engine.SkeletalMeshComponent")
    if not valid(class) then error("SkeletalMeshComponent unavailable") end
    local parts = {}
    local function collect(part)
        -- UE4SS c838a8ac also wraps entries of plain Lua tables in
        -- RemoteUnrealParam. Unwrap before testing the component's owner.
        if part and not part.IsValid and part.get then part = part:get() end
        if valid(part) and not same(part, body) and same(part:GetOwner(), pawn) then
            parts[part:GetFullName()] = part
        end
    end
    local list = pawn:K2_GetComponentsByClass(class)
    if type(list) == "table" and not list.ForEach then
        for _, part in ipairs(list) do collect(part) end
    else
        list:ForEach(function(_, item) collect(item) end)
    end
    return parts
end

-- Only undo flags we set. Never propagate to children, equipment or other actors.
local function visibility(parts, active, appearance)
    local hidden = {}
    for id, part in pairs(parts) do
        local ours = appearance.hidden[id] == part:GetAddress()
        local shouldHide = active and headParts[pathOf(part:GetSkeletalMeshAsset())]
        if shouldHide then
            if part.bHiddenInGame == false then
                part:SetHiddenInGame(true, false)
                ours = true
            end
            if ours then hidden[id] = part:GetAddress() end
        elseif ours and part.bHiddenInGame == true then
            part:SetHiddenInGame(false, false)
        end
    end
    appearance.hidden = hidden
    if active and next(hidden) then logOnce("hidden", "Hiding local head parts.") end
end

local function clearMaterials(body,appearance)
    -- A game-driven wardrobe change can already have installed new materials.
    for slot in pairs(appearance.slots) do
        if pathOf(body:GetMaterial(slot)) == appearance.route.material then
            body:SetMaterial(slot, nil)
        end
    end
end

local function applyMaterials(body,appearance)
    local route = appearance.route
    -- Palworld may apply dynamic body materials after equipping an item.
    for slot = 0, body:GetNumMaterials() - 1 do
        if pathOf(body:GetMaterial(slot)) ~= route.material then
            local material = asset(route.material, "/Script/Engine.MaterialInstanceConstant")
            if material then
                body:SetMaterial(slot, material)
                appearance.slots[slot] = true
            end
        end
    end
end

local updateFit, animateSeat, watchSeat, watchGlider

-- The inventory has its own actor. Character creation uses the same actor
-- class, so resolve it only through this player's inventory widget and the
-- in-game capture set. Never look up player characters by class.
local menuClass = "/Game/Pal/Blueprint/UI/UserInterface/MainMenu/InventoryEquipment/WBP_InventoryEquipment.WBP_InventoryEquipment_C"
local scene = "/Game/Pal/Blueprint/UI/SceneCaptureWidget/"
local function sceneClass(name)
    return scene..name.."."..name.."_C"
end

local preview, widgetPath, nextSearch = nil, nil, 0
local hookReady, checkingMenu, widgetHook = false,false,false
local widgetID, closeHook, actorEndHook, copyHook = nil, false, false, false
local quiet, needsRefresh, weaponChanged = false, false, false
local menuSessions, pendingDisplay = 0, nil
local initialMenuProbe = true

local function menuEventsReady()
    return hookReady and widgetHook and closeHook and actorEndHook and copyHook
end

local function closeInventory()
    pendingDisplay = nil
    if preview and preview.open and menuSessions < 12 then
        menuSessions = menuSessions+1
        logOnce("inventory-stats"..menuSessions,string.format(
            "Inventory closed: idle=%d, refreshes=%d, fallback scans=%d, weapon events=%d, peak refresh=%.1f ms",
            preview.idle,preview.updates,preview.scans,preview.copies,preview.peak))
        preview.idle,preview.updates,preview.scans,preview.copies,preview.peak = 0,0,0,0,0
    end
    widgetID,widgetPath,nextSearch,quiet,needsRefresh,weaponChanged = nil,nil,0,false,false,false
    -- A hidden widget may be recycled. Keep the original outfit until
    -- a different actor is observed or this one is restored.
    if preview then preview.open,preview.observed = false,false end
end

local function rememberWidget(context)
    local menu = context:get()
    local pawn = ownedBody()
    if pawn and typed(menu,menuClass) and same(menu:GetOwningPlayerPawn(),pawn) then
        pendingDisplay = nil
        widgetPath = menu:GetFullName():match(" (.+)$")
        widgetID,quiet,needsRefresh = menu:GetAddress(),false,true
        nextSearch = 0
    end
end
local function inventoryActor(pawn, tick, expected)
    -- Once Construct/Destruct are available we don't need a world search
    -- every 400 ms while the inventory is closed.
    if not expected and not widgetID and menuEventsReady() and not needsRefresh and not initialMenuProbe then return end
    local kind = StaticFindObject(sceneClass("BP_PalPlayerCaptureSet_InGame"))
    if not valid(kind) then return end
    -- The first Construct may predate hook registration. Check for a
    -- pre-existing capture once, then rely on the lifetime callbacks.
    if menuEventsReady() then initialMenuProbe = false end
    local function inspect(menu)
        if not typed(menu,menuClass) or (not expected and not menu:IsVisible())
            or not same(menu:GetOwningPlayerPawn(),pawn) then return end
        local render = menu.WBP_PalPlayerInframeRender
        if not typed(render,sceneClass("WBP_PalPlayerInframeRender")) or (not expected and not render:IsVisible()) then return end
        local camera = render.CaptureCamera
        if not valid(camera) or not camera:IsA(kind) or not same(camera:GetWorld(),pawn:GetWorld()) then return end
        local child = camera.ChildActor
        if not valid(child) or not same(child:GetOwner(),camera) then return end
        local actor = child.ChildActor
        if expected and not same(actor,expected) then return end
        if typed(actor,sceneClass("BP_Player_ForUI")) and same(actor:GetParentActor(),camera)
            and same(actor:GetWorld(),pawn:GetWorld()) and not same(actor,pawn) then
            return actor
        end
    end
    if widgetPath then
        local actor = inspect(StaticFindObject(widgetPath))
        if actor then return actor end
        widgetPath = nil
    end
    -- A known widget already proves camera ownership and world. Never
    -- enumerate the world's actors on that path. Limit fallback searches
    -- when a transient widget cannot be resolved again by name.
    if not expected then
        if tick < nextSearch then return end
        nextSearch = tick + 2
        if not valid(helpers.GetGameplayStatics():GetActorOfClass(pawn,kind)) then return end
    end
    if hookReady and preview and state and preview.route == state.route then
        nextSearch = tick + 10
    end
    if preview then preview.scans = preview.scans+1 end
    for _,menu in ipairs(FindAllOf("WBP_InventoryEquipment_C") or {}) do
        local actor = inspect(menu)
        if actor then
            widgetPath = menu:GetFullName():match(" (.+)$")
            widgetID = menu:GetAddress()
            return actor
        end
    end
end

-- A miss on a transient widget path used to restart a global scan every
-- two seconds. With verified lifetime hooks, wait for an actual change.
-- No widget pointers survive a callback. Never mutate via a cached address.
-- While a confirmed capture is idle, no widget lookup is needed. Check only
-- identity through the viewport. Numeric addresses are never dereferenced.
-- All writes, including an outfit change, still go through ownedBody().
local function idleCapture()
    if not (preview and preview.open and preview.observed and menuEventsReady()
        and state and preview.route == state.route and widgetID and not needsRefresh) then return false end
    local view = helpers.GetGameViewportClient()
    if not valid(view) then return false end
    local controller = helpers.GetGameplayStatics():GetPlayerController(view,0)
    if not valid(controller) or not controller:IsLocalPlayerController() then return false end
    local pawn = controller:K2_GetPawn()
    if not valid(pawn) or pawn:GetAddress() ~= state.pawn or not pawn:IsLocallyControlled()
        or not same(pawn:GetWorld(),view:GetWorld()) then return false end
    local body = pawn.Mesh
    if not valid(body) or body:GetAddress() ~= state.body then return false end
    local mesh = body:GetSkeletalMeshAsset()
    return valid(mesh) and mesh:GetAddress() == preview.field
end

local function stableMenu(pawn)
    if not preview or not preview.open or needsRefresh or not widgetPath
        or not state or preview.route ~= state.route then return false end
    if preview.transient then return true end
    local menu = StaticFindObject(widgetPath)
    if not valid(menu) then
        -- Some transient UI names cannot be looked up again. Only wait on
        -- events when both lifetime notifications are available. The field
        -- mesh and local player are still verified before every early return.
        preview.transient = hookReady and closeHook and actorEndHook and preview.observed
        return preview.transient
    end
    if menu:GetAddress() ~= widgetID or not menu:IsVisible()
        or not same(menu:GetOwningPlayerPawn(),pawn) then return false end
    local render = menu.WBP_PalPlayerInframeRender
    if not valid(render) or not render:IsVisible() then return false end
    local camera = render.CaptureCamera
    local child = valid(camera) and camera.ChildActor
    local actor = valid(child) and child.ChildActor
    if not valid(actor) or actor:GetAddress() ~= preview.actor then return false end
    local part = preview.model and StaticFindObject(preview.model)
    if not valid(part) then return hookReady and preview.observed end
    return part:GetAddress() == preview.part and same(part:GetOwner(),actor)
        and pathOf(part:GetSkeletalMeshAsset()) == preview.route.mesh
end

local function updateInventory(pawn, body, tick, expected)
    if not state and not preview then return end
    local actor = inventoryActor(pawn,tick,expected)
    if not actor then return end
    needsRefresh = false
    -- A weapon copy need not rebuild the head, body or material lists.
    if weaponChanged and not expected and preview and state and state.route == preview.route
        and actor:GetAddress() == preview.actor and preview.open then
        weaponChanged = false
        local model = StaticFindObject(preview.model)
        if valid(model) and model:GetAddress() == preview.part and same(model:GetOwner(),actor)
            and pathOf(model:GetSkeletalMeshAsset()) == state.route.mesh
            and pathOf(body:GetSkeletalMeshAsset()) == state.route.mesh then
            if updateFit then updateFit(actor,model,true,true) end
            return
        end
    end
    weaponChanged = false
    local parts = components(actor,nil)
    local model
    for _,part in pairs(parts) do
        if part:GetFName():ToString() == "SkeletalMesh" then
            if model then return end
            model = part
        end
    end
    if not model then return end
    parts[model:GetFullName()] = nil
    local id = actor:GetFullName().."#"..actor:GetAddress().."/"..model:GetAddress()
    if preview and preview.id ~= id then preview = nil end

    local field = body:GetSkeletalMeshAsset()
    local route = state and state.route
    if route and pathOf(field) ~= route.mesh then route = nil end
    local current = pathOf(model:GetSkeletalMeshAsset())
    if preview and (route ~= preview.route or current ~= preview.route.mesh) then
        -- If the game already equipped something else, keep its new mesh.
        if current == preview.route.mesh then
            local original = asset(preview.original, "/Script/Engine.SkeletalMesh")
            if not original or not same(inventoryActor(pawn,tick,expected),actor)
                or not valid(model) or not same(model:GetOwner(),actor)
                or pathOf(model:GetSkeletalMeshAsset()) ~= current then return end
            model:SetSkeletalMeshAsset(original)
            if pathOf(model:GetSkeletalMeshAsset()) ~= preview.original then return end
        end
        if updateFit then updateFit(actor,model,false,true) end
        visibility(parts,false,preview)
        clearMaterials(model,preview)
        preview = nil
        logOnce("inventory-off","Inventory appearance restored.")
    end
    if not route then return end
    if not preview then
        -- Both sides must independently match the same selected outfit.
        if outfits[current] ~= route then return end
        local material = StaticFindObject(route.material)
        if pathOf(material) ~= route.material then return end
        model:SetSkeletalMeshAsset(field)
        if pathOf(model:GetSkeletalMeshAsset()) ~= route.mesh then return end
        preview = {id=id, original=current, route=route, hidden={}, slots={},
                   actor=actor:GetAddress(), part=model:GetAddress(), model=model:GetFullName():match(" (.+)$"),
                   field=field:GetAddress(), updates=0, scans=0, idle=0, copies=0, peak=0}
        logOnce("inventory-on","Inventory avatar applied.")
    end
    preview.open,preview.transient = true,false
    -- The UI can signal a wardrobe change before the field timer has
    -- selected a route. Consume that hint only after validating the actual
    -- local capture chain, model and outfit above.
    preview.observed = preview.observed or expected ~= nil or pendingDisplay == preview.actor
    pendingDisplay = nil
    preview.updates = preview.updates+1
    visibility(parts,true,preview)
    applyMaterials(model,preview)
    if updateFit then updateFit(actor,model,pathOf(model:GetSkeletalMeshAsset()) == route.mesh,true) end
end

-- Optional visual alignment is inserted here by the MO2 exporter.

local function release(body, parts)
    visibility(parts, false, state)
    local anim = body:GetAnimInstance()
    if state.layer and valid(anim) then
        local layer = StaticFindObject(state.layer)
        if valid(layer) and valid(anim:GetLinkedAnimLayerInstanceByClass(layer)) then
            anim:UnlinkAnimClassLayers(layer)
        end
    end
    clearMaterials(body,state)
    state = nil
    logOnce("restored", "Released local appearance on outfit change.")
end

local function link(body, route)
    if not route.layer then return end
    local anim = body:GetAnimInstance()
    if not valid(anim) then return end
    local layer = asset(route.layer, "/Script/Engine.AnimBlueprintGeneratedClass")
    if not layer then return end
    if not valid(anim:GetLinkedAnimLayerInstanceByClass(layer)) then
        anim:LinkAnimClassLayers(layer)
    end
    if valid(anim:GetLinkedAnimLayerInstanceByClass(layer)) then
        state.layer = route.layer
        logOnce(route.layer, "Linked " .. route.layer)
    else
        logOnce("unlinked" .. route.layer, "Layer did not link: " .. route.layer)
    end
end

local private = {}
for _, route in pairs(outfits) do private[route.mesh] = route end

-- No UObject references survive a tick. Resolve the pawn and all owners again
-- after respawn, travel, model changes and possession changes.
local tick = 0
-- OnAppliedBodyMesh_Binded belongs to the inventory/creator display actor.
-- Run after its own mesh change, before the next capture when possible.
-- Keep a timer fallback on older UE4SS builds.
local function refreshMenu(pawn,body,expected)
    if checkingMenu then return end
    checkingMenu = true
    local start = os and os.clock and os.clock()
    local ok,err = pcall(updateInventory,pawn,body,tick,expected)
    checkingMenu = false
    if start then
        local ms = (os.clock()-start)*1000
        if preview then preview.peak = math.max(preview.peak,ms) end
        if ms >= 8 then
            local mode = expected and "callback" or "poll"
            logOnce("inventory-slow-"..mode,string.format("Inventory %s took %.1f ms",mode,ms))
        end
    end
    if not ok then logOnce("inventory","Inventory skipped: "..tostring(err)) end
end

local function onDisplayMesh(context)
    if checkingMenu then return end
    local actor = context:get()
    if not state then
        if widgetID and valid(actor) then pendingDisplay = actor:GetAddress() end
        return
    end
    if preview and preview.open and preview.observed and state.route == preview.route
        and valid(actor) and actor:GetAddress() == preview.actor and not needsRefresh then
        -- A notification may be repeated without a mesh change. Read the
        -- event's component directly, never save or reconstruct a UObject.
        local model = actor.SkeletalMesh
        if valid(model) and model:GetAddress() == preview.part and same(model:GetOwner(),actor)
            and pathOf(model:GetSkeletalMeshAsset()) == preview.route.mesh
            and pathOf(model:GetMaterial(0)) == preview.route.material and idleCapture() then return end
    end
    if not typed(actor,sceneClass("BP_Player_ForUI"))
        or not typed(actor:GetParentActor(),sceneClass("BP_PalPlayerCaptureSet_InGame")) then return end
    if widgetID then pendingDisplay = actor:GetAddress() end
    local pawn,body = ownedBody()
    if pawn and pawn:GetAddress()==state.pawn and body:GetAddress()==state.body
        and pathOf(body:GetSkeletalMeshAsset()) == state.route.mesh then
        quiet = false
        refreshMenu(pawn,body,actor)
    end
end

local function menuHook(name,fn)
    if not valid(StaticFindObject(name)) then return false end
    local ok,err = pcall(RegisterHook,name,function(context)
        local success,reason = pcall(fn,context:get())
        if not success then logOnce(name,"Inventory event skipped: "..tostring(reason)) end
    end)
    if not ok then logOnce(name,"Inventory hook unavailable: "..tostring(err)) end
    return ok
end

local function watchMenu()
    if type(RegisterHook) ~= "function" then return end
    -- Remember only the name. Ownership and the capture chain are checked
    -- again on every use, including when a widget is recycled after travel.
    local construct = menuClass..":Construct"
    if not widgetHook and valid(StaticFindObject(construct)) then
        local ok,err = pcall(RegisterHook,construct,function(context)
            local success,reason = pcall(rememberWidget,context)
            if not success then logOnce("widget-error","Inventory widget skipped: "..tostring(reason)) end
        end)
        widgetHook = ok
        if not ok then logOnce("widget-hook","Inventory widget fallback: "..tostring(err)) end
    end
    local display = sceneClass("BP_Player_ForUI")..":"
    closeHook = closeHook or menuHook(menuClass..":Destruct",function(menu)
        if valid(menu) and menu:GetAddress() == widgetID then closeInventory() end
    end)
    actorEndHook = actorEndHook or menuHook(display.."ReceiveEndPlay",function(actor)
        if preview and valid(actor) and actor:GetAddress() == preview.actor then
            closeInventory()
            preview = nil
        end
    end)
    copyHook = copyHook or menuHook(display.."CopyWeapon",function(actor)
        if updateFit and preview and preview.open and valid(actor) and actor:GetAddress() == preview.actor then
            preview.copies = preview.copies+1
            weaponChanged,needsRefresh = true,true
        end
    end)
    if hookReady then return end
    local name = display.."OnAppliedBodyMesh_Binded"
    if not valid(StaticFindObject(name)) then return end
    hookReady = true
    local ok,err = pcall(RegisterHook,name,function(context)
        local success,reason = pcall(onDisplayMesh,context)
        if not success then logOnce("display-hook","Inventory callback skipped: "..tostring(reason)) end
    end)
    if not ok then hookReady = false; logOnce("hook-error","Inventory timer fallback: "..tostring(err)) end
end

local retry = {}
local function update()
    tick = tick + 1
    if idleCapture() then
        preview.idle = preview.idle+1
        if preview.idle == 1 then logOnce("event-idle","Inventory idle; event-driven updates.") end
        quiet = true
        return
    end
    quiet = false
    local pawn, body = ownedBody()
    if not pawn then
        if preview and preview.open then closeInventory() end
        return
    end
    local id = pawn:GetFullName() .. "#" .. pawn:GetAddress() .. "/" .. body:GetAddress()
    if state and state.id ~= id then
        closeInventory()
        state,preview = nil,nil
    end
    local current = pathOf(body:GetSkeletalMeshAsset())
    if weaponChanged and preview and preview.open and state and preview.route == state.route
        and current == state.route.mesh then
        quiet = true
        return pawn,body
    end
    if state and current == state.route.mesh and stableMenu(pawn) then
        -- Keep checking the local outfit. Skip all part lists, equipment
        -- walks, animation and material work until a change or close.
        preview.idle = preview.idle+1
        if preview.idle == 1 then logOnce("idle","Inventory idle; part scans suspended.") end
        quiet = true
        return
    end
    if current then
        logOnce("owner", "Confirmed owning player and body.")
        if not outfits[current] and not private[current] then
            logOnce("vanilla", "No matching outfit. Keeping the original model.")
        end
    end
    local route = outfits[current] or private[current]
    if updateFit and (not state or current ~= state.route.mesh) then
        updateFit(pawn,body,false)
    end
    if not state and not route then return pawn, body end
    local parts = components(pawn, body)
    if state and current ~= state.route.mesh then
        release(body, parts)
    end
    if not route then return pawn, body end

    if not state then
        if (retry[route] or 0) > tick then return end
        retry[route] = tick + 25
        local replacement = asset(route.mesh, "/Script/Engine.SkeletalMesh")
        local material = asset(route.material, "/Script/Engine.MaterialInstanceConstant")
        if not replacement or not material then return end
        -- Asset loading can dispatch engine work. Re-check before any changes.
        local owner, target = ownedBody()
        if not same(owner, pawn) or not same(target, body)
            or pathOf(body:GetSkeletalMeshAsset()) ~= current then return end
        if current ~= route.mesh then body:SetSkeletalMeshAsset(replacement) end
        if pathOf(body:GetSkeletalMeshAsset()) ~= route.mesh then
            logOnce("failed" .. route.mesh, "Mesh swap failed: " .. route.mesh)
            return
        end
        retry[route] = nil
        state = { id = id, pawn = pawn:GetAddress(), body = body:GetAddress(),
                  route = route, hidden = {}, slots = {}, nextLink = 0 }
        logOnce("selected" .. route.mesh, "Selected " .. route.mesh)
    end

    visibility(parts, true, state)
    applyMaterials(body,state)
    if route.layer and tick >= state.nextLink then
        state.nextLink = tick + 5
        link(body, route)
    end
    if updateFit then
        updateFit(pawn,body,pathOf(body:GetSkeletalMeshAsset()) == state.route.mesh)
    end
    return pawn, body
end

if type(LoopInGameThreadWithDelay) ~= "function" then
    logOnce("timer", "UE4SS game-thread timer unavailable. No changes made.")
    return
end
logOnce("start", "Started, waiting for a locally controlled player.")
if animateSeat then
    LoopInGameThreadWithDelay(25, function()
        if quiet and not (state and state.seat) then return false end
        local ok,err = pcall(animateSeat)
        if not ok then logOnce("seat-error","Chair skipped: "..tostring(err)) end
        return false
    end)
end
LoopInGameThreadWithDelay(200, function()
    local prior = state
    local start = os and os.clock and os.clock()
    local ok, pawn, body = pcall(update)
    if start then
        local ms = (os.clock()-start)*1000
        if ms >= 8 and state and state == prior then
            logOnce("body-slow","Body update took "..tostring(ms).." ms")
        end
    end
    if not ok then
        logOnce("update", "Update failed: " .. tostring(pawn))
    elseif pawn then
        if watchSeat and tick % 5 == 1 then
            local ok,err = pcall(watchSeat)
            if not ok then logOnce("seat-watcher","Seat hook skipped: "..tostring(err)) end
        end
        if watchGlider and tick % 5 == 1 then
            local ok,err = pcall(watchGlider)
            if not ok then logOnce("glider-watcher","Glider hook skipped: "..tostring(err)) end
        end
        if not menuEventsReady() and tick % 5 == 1 then
            local watched,problem = pcall(watchMenu)
            if not watched then logOnce("menu-monitor","Inventory monitor skipped: "..tostring(problem)) end
        end
        refreshMenu(pawn,body,nil)
    end
    return false
end)
