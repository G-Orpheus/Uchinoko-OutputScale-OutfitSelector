-- Generated outfit and head allowlists precede this file. All changes are
-- local visuals. Only explicitly shared routes use the world's player list.
local helpers = require("UEHelpers")
local mine, peers, reported = {key=""}, {}, {}
local private, shared = {}, false
for _,route in pairs(outfits) do
    private[route.mesh] = route
    if route.others == true then shared = true end
end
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
    if not valid(o) then return false end
    if class:sub(1,6) == "/Game/" and pathOf(o:GetClass()) == class then return true end
    local t = StaticFindObject(class)
    return valid(t) and o:IsA(t)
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

-- Store identity only. A pawn can disappear or its roster index can move
-- between a notification and the game-thread callback.
local function peerBody(owner,ps)
    local self = owner:GetController().PlayerState
    if not valid(self) or not typed(ps,"/Script/Pal.PalPlayerState") or same(ps,self) then return end
    local pawn = ps:GetPawn()
    if not typed(pawn,"/Script/Pal.PalPlayerCharacter") or same(pawn,owner)
        or pawn:IsLocallyControlled() or not same(pawn:GetWorld(),owner:GetWorld())
        or not same(pawn.PlayerState,ps) then return end
    local body = pawn.Mesh
    if valid(body) and same(body:GetOwner(),pawn) then return pawn,body end
end

local function bodyFor(slot)
    if slot == mine then return ownedBody() end
    if peers[slot.id] ~= slot then return end
    local owner = ownedBody()
    if not owner then return end
    local gs,view = helpers.GetGameplayStatics(),helpers.GetGameViewportClient()
    local count = gs:GetNumPlayerStates(view)
    local ps = slot.index < count and gs:GetPlayerState(view,slot.index)
    if not valid(ps) or ps:GetAddress() ~= slot.ps then
        for i=0,count-1 do
            local candidate = gs:GetPlayerState(view,i)
            if valid(candidate) and candidate:GetAddress() == slot.ps then
                ps,slot.index = candidate,i
                break
            end
        end
    end
    if not valid(ps) or ps:GetAddress() ~= slot.ps then return end
    local pawn,body = peerBody(owner,ps)
    if pawn and pawn:GetAddress() == slot.id and pawn:GetFullName() == slot.name then
        return pawn,body
    end
end

local function slotFor(pawn)
    if not valid(pawn) then return end
    if same(pawn,ownedBody()) then return mine end
    local slot = shared and peers[pawn:GetAddress()]
    if slot and slot.name == pawn:GetFullName() then return slot end
end

-- Same package/object FName convention as UE4SS BPModLoaderMod on UE 5.1.
local function asset(path, class)
    -- Searching the live object list for a cooked /Game/ path is expensive.
    -- Resolve the allowlisted package directly. Some loaders only support
    -- the resident object lookup, so keep that as the fallback.
    local package, name = path:match("^(.+)%.([^%.]+)$")
    local registry = StaticFindObject("/Script/AssetRegistry.Default__AssetRegistryHelpers")
    if package and valid(registry) then
        local ok,object = pcall(function()
            return registry:GetAsset({
                PackageName = helpers.FindOrAddFName(package),
                AssetName = helpers.FindOrAddFName(name)
            })
        end)
        if ok and pathOf(object) == path and typed(object, class) then return object end
    end
    local object = StaticFindObject(path)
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

local function applyMaterials(body,appearance,material)
    local route = appearance.route
    -- Palworld may apply dynamic body materials after equipping an item.
    for slot = 0, body:GetNumMaterials() - 1 do
        if pathOf(body:GetMaterial(slot)) ~= route.material then
            material = material or asset(route.material, "/Script/Engine.MaterialInstanceConstant")
            if not material then return false end
            body:SetMaterial(slot, material)
            appearance.slots[slot] = true
        end
    end
    return true
end

-- One-shot jobs share a key only while pending. A map change invalidates all
-- callbacks from the old world, including delayed retries. Never keep a UObject.
local pending = {}
local function defer(key,ms,fn)
    if pending[key] then return end
    local token = {}
    pending[key] = token
    local ok,err = pcall(ExecuteInGameThreadWithDelay,ms,function()
        if pending[key] ~= token then return end
        pending[key] = nil
        local success,reason = pcall(fn)
        if not success then logOnce("job-"..key,key.." skipped: "..tostring(reason)) end
    end)
    if not ok or err == false then
        pending[key] = nil
        logOnce("defer-"..key,"Cannot queue "..key..": "..tostring(err))
    end
end

local requestBody, requestMenu
local updateFit, watchSeat, watchGlider, requestEquipment

-- The inventory has its own actor. Character creation uses the same actor
-- class, so resolve it only through this player's inventory widget and the
-- in-game capture set. Never look up player characters by class.
local menuClass = "/Game/Pal/Blueprint/UI/UserInterface/MainMenu/InventoryEquipment/WBP_InventoryEquipment.WBP_InventoryEquipment_C"
local scene = "/Game/Pal/Blueprint/UI/SceneCaptureWidget/"
local function sceneClass(name)
    return scene..name.."."..name.."_C"
end

local preview, widgetPath
local hookReady, checkingMenu, widgetHook = false,false,false
local widgetID, closeHook, actorEndHook, copyHook = nil, false, false, false
local needsRefresh, weaponChanged = false, false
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
    widgetID,widgetPath,needsRefresh,weaponChanged = nil,nil,false,false
    pending.menu, pending.show = nil,nil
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
        widgetID,needsRefresh = menu:GetAddress(),true
        -- Construct precedes camera creation. The display callback usually
        -- applies the avatar immediately; only probe if it never arrives.
        requestMenu(true)
    end
end
local function inventoryActor(pawn, expected)
    -- A view created before the hooks were ready may already be open.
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
        local widget = StaticFindObject(widgetPath)
        if valid(widget) and widget:GetAddress() == widgetID then
            return inspect(widget)
        end
        widgetPath = nil
    end
    if not expected and not valid(helpers.GetGameplayStatics():GetActorOfClass(pawn,kind)) then return end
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

-- Reject duplicate display events using identities only. Do not retain or
-- dereference an old UObject, even if the UI reuses a widget after travel.
local function idleCapture()
    local state = mine.current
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

-- BP_Player_ForUI.SkeletalMesh is a TrivialObject in some UE4SS builds.
-- A component shortcut is usable only if it matches the previously verified
-- capture. Otherwise fall through to the complete component/owner checks.
local function previewBody(actor)
    local model = actor.SkeletalMesh
    if not valid(model) then
        model = actor:GetComponentByClass(StaticFindObject("/Script/Engine.SkeletalMeshComponent"))
    end
    if valid(model) and model:GetAddress() == preview.part and same(model:GetOwner(),actor) then
        return model
    end
end

local function updateInventory(pawn, body, expected)
    local state = mine.current
    if not state and not preview then return end
    local actor = inventoryActor(pawn,expected)
    if not actor then return end
    needsRefresh = false
    -- A weapon copy need not rebuild the head, body or material lists.
    if weaponChanged and not expected and preview and state and state.route == preview.route
        and actor:GetAddress() == preview.actor and preview.open then
        weaponChanged = false
        local model = previewBody(actor)
        if model and pathOf(model:GetSkeletalMeshAsset()) == state.route.mesh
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
            if not original or not same(inventoryActor(pawn,expected),actor)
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
        if pathOf(body:GetMaterial(0)) ~= route.material then return end
        model:SetSkeletalMeshAsset(field)
        if pathOf(model:GetSkeletalMeshAsset()) ~= route.mesh then return end
        preview = {id=id, original=current, route=route, hidden={}, slots={},
                   actor=actor:GetAddress(), part=model:GetAddress(),
                   field=field:GetAddress(), updates=0, scans=0, idle=0, copies=0, peak=0}
        logOnce("inventory-on","Inventory avatar applied.")
    end
    preview.open = true
    -- The UI can signal a wardrobe change before the field character has
    -- selected a route. Consume that hint only after validating the actual
    -- local capture chain, model and outfit above.
    preview.observed = preview.observed or expected ~= nil or pendingDisplay == preview.actor
    pendingDisplay = nil
    preview.updates = preview.updates+1
    visibility(parts,true,preview)
    local material = body:GetMaterial(0)
    applyMaterials(model,preview,pathOf(material) == route.material and material or nil)
    if updateFit then updateFit(actor,model,pathOf(model:GetSkeletalMeshAsset()) == route.mesh,true) end
end

-- Optional visual alignment is inserted here by the MO2 exporter.

local function release(body, parts, state)
    visibility(parts, false, state)
    local anim = body:GetAnimInstance()
    if state.layer and valid(anim) then
        local layer = asset(state.layer, "/Script/Engine.AnimBlueprintGeneratedClass")
        if valid(layer) and valid(anim:GetLinkedAnimLayerInstanceByClass(layer)) then
            anim:UnlinkAnimClassLayers(layer)
        end
    end
    clearMaterials(body,state)
    logOnce("restored", "Released local appearance on outfit change.")
end

local function link(body, route, state)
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

local function refreshMenu(pawn,body,expected)
    if checkingMenu then return end
    checkingMenu = true
    local start = os and os.clock and os.clock()
    local ok,err = pcall(updateInventory,pawn,body,expected)
    checkingMenu = false
    if start then
        local ms = (os.clock()-start)*1000
        if preview then preview.peak = math.max(preview.peak,ms) end
        if ms >= 8 then
            local mode = expected and "callback" or "deferred"
            logOnce("inventory-slow-"..mode,string.format("Inventory %s took %.1f ms",mode,ms))
        end
    end
    if not ok then logOnce("inventory","Inventory skipped: "..tostring(err)) end
end

requestMenu = function(opening)
    defer(opening and "show" or "menu",opening and 250 or 1,function()
        if not needsRefresh or not widgetID then return end
        local pawn,body = ownedBody()
        if not pawn then return end
        local state = mine.current
        if not state or pathOf(body:GetSkeletalMeshAsset()) ~= state.route.mesh then
            requestBody()
        else
            refreshMenu(pawn,body,nil)
        end
    end)
end

local function onDisplayMesh(context)
    local state = mine.current
    if checkingMenu then return end
    local actor = context:get()
    if state and preview and preview.open and preview.observed and state.route == preview.route
        and valid(actor) and actor:GetAddress() == preview.actor and not needsRefresh then
        -- A notification may be repeated without a mesh change. Read the
        -- event's component directly, never save or reconstruct a UObject.
        local model = previewBody(actor)
        if model and pathOf(model:GetSkeletalMeshAsset()) == preview.route.mesh
            and pathOf(model:GetMaterial(0)) == preview.route.material and idleCapture() then
            preview.idle = preview.idle+1
            return
        end
    end
    if not typed(actor,sceneClass("BP_Player_ForUI"))
        or not typed(actor:GetParentActor(),sceneClass("BP_PalPlayerCaptureSet_InGame")) then return end
    if widgetID then pendingDisplay = actor:GetAddress() end
    local pawn,body = ownedBody()
    if pawn and state and pawn:GetAddress()==state.pawn and body:GetAddress()==state.body
        and pathOf(body:GetSkeletalMeshAsset()) == state.route.mesh then
        refreshMenu(pawn,body,actor)
    elseif widgetID then
        requestBody()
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
        if valid(menu) and menu:GetAddress() == widgetID then
            closeInventory()
            requestBody()
        end
    end)
    actorEndHook = actorEndHook or menuHook(display.."ReceiveEndPlay",function(actor)
        if preview and valid(actor) and actor:GetAddress() == preview.actor then
            closeInventory()
            preview = nil
            requestBody()
        end
    end)
    copyHook = copyHook or menuHook(display.."CopyWeapon",function(actor)
        if updateFit and preview and preview.open and valid(actor) and actor:GetAddress() == preview.actor then
            preview.copies = preview.copies+1
            weaponChanged,needsRefresh = true,true
            requestMenu()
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
    if not ok then hookReady = false; logOnce("hook-error","Inventory event unavailable: "..tostring(err)) end
end

-- Reacquire and revalidate the owner after every event, never write via
-- a reference that survived an asynchronous load or a previous possession.
local function update(slot)
    local state = slot.current
    local pawn,body = bodyFor(slot)
    if not pawn then return end
    local id = pawn:GetFullName() .. "#" .. pawn:GetAddress() .. "/" .. body:GetAddress()
    if state and state.id ~= id then
        if slot == mine then
            closeInventory()
            preview = nil
        end
        state,slot.current,slot.launch = nil,nil,nil
    end
    -- The default spawn mesh may belong to another outfit or sex.
    if not pawn:IsCharacterMakeInfoInitialized() or body:IsApplyingMakeInfo() then
        return nil,nil,true
    end
    local current = pathOf(body:GetSkeletalMeshAsset())
    if not current then return nil,nil,true end
    local route = outfits[current] or private[current]
    if slot == mine then
        logOnce("owner", "Confirmed owning player and body.")
    elseif not (route and route.others == true) then
        if not state then return pawn,body end
        route = nil
    end
    if not route then logOnce("vanilla", "No matching outfit. Keeping the original model.") end
    if updateFit and (not state or current ~= state.route.mesh) then
        updateFit(pawn,body,false,false,false,slot)
    end
    if not state and not route then return pawn, body end
    local parts = components(pawn, body)
    if state and current ~= state.route.mesh then
        release(body, parts, state)
        state,slot.current = nil,nil
    end
    if not route then return pawn, body end

    local entering,material = not state,nil
    if entering then
        local replacement = asset(route.mesh, "/Script/Engine.SkeletalMesh")
        material = asset(route.material, "/Script/Engine.MaterialInstanceConstant")
        if not replacement or not material then return nil,nil,true end
        -- Asset loading can dispatch engine work. Re-check before any changes.
        local owner, target = bodyFor(slot)
        if not same(owner, pawn) or not same(target, body)
            or pathOf(body:GetSkeletalMeshAsset()) ~= current then return nil,nil,true end
        if current ~= route.mesh then body:SetSkeletalMeshAsset(replacement) end
        if pathOf(body:GetSkeletalMeshAsset()) ~= route.mesh then
            logOnce("failed" .. route.mesh, "Mesh swap failed: " .. route.mesh)
            return nil,nil,true
        end
        state = { id = id, pawn = pawn:GetAddress(), body = body:GetAddress(),
                  route = route, hidden = {}, slots = {} }
        slot.current = state
        local label = slot == mine and "Selected " or "Selected for another player "
        logOnce(label .. route.mesh, label .. route.mesh)
    end

    visibility(parts, true, state)
    local painted = applyMaterials(body,state,material)
    if route.layer then
        state.layer = nil
        link(body,route,state)
    end
    if updateFit then
        updateFit(pawn,body,pathOf(body:GetSkeletalMeshAsset()) == state.route.mesh,false,entering,slot)
    end
    return pawn,body,not painted or (route.layer and not state.layer)
end

if type(RegisterHook) ~= "function" or type(ExecuteInGameThreadWithDelay) ~= "function" then
    logOnce("api","UE4SS hooks and delayed game-thread callbacks are required. No changes made.")
    return
end

local updating = false
local function listen(path,fn)
    local ok,err = pcall(RegisterHook,path,function(context,...)
        if updating or checkingMenu then return end
        local success,reason = pcall(fn,context:get(),...)
        if not success then logOnce(path,"Event skipped: "..tostring(reason)) end
    end)
    if not ok then logOnce(path,"Event unavailable: "..path.." "..tostring(err)) end
    return ok
end

-- Discover existing players on possession and newcomers on their first
-- notification. A pre-replication event gets a finite grace period.
local rosterOwner, waiting = nil, {}
local function discover()
    local owner = ownedBody()
    if not owner then return end
    local gs,view = helpers.GetGameplayStatics(),helpers.GetGameViewportClient()
    local found = {}
    for i=0,gs:GetNumPlayerStates(view)-1 do
        local ps = gs:GetPlayerState(view,i)
        local pawn = peerBody(owner,ps)
        if pawn then
            local id,name = pawn:GetAddress(),pawn:GetFullName()
            local slot = peers[id]
            local fresh = not slot or slot.ps ~= ps:GetAddress() or slot.name ~= name
            if fresh then
                slot = {key="/"..id, id=id, name=name, ps=ps:GetAddress()}
            end
            slot.index,found[id] = i,slot
            if fresh or waiting[id] then requestBody(false,slot) end
            waiting[id] = nil
        end
    end
    peers = found
    for id,left in pairs(waiting) do
        if left <= 1 then waiting[id] = nil else waiting[id] = left-1 end
    end
    if next(waiting) then defer("roster",250,discover) end
end

local function characterChanged(pawn)
    if not valid(pawn) then return end
    local slot = slotFor(pawn)
    if slot then
        requestBody(false,slot)
    elseif shared and typed(pawn,"/Script/Pal.PalPlayerCharacter") and not pawn:IsLocallyControlled() then
        local id = pawn:GetAddress()
        waiting[id] = waiting[id] or 5
        defer("roster",1,discover)
    end
end

-- On 1.1.1 the slot event comes before the asynchronous mesh load. This BP
-- receives a separate completion for the body, hair and head, in any order.
local applied = "/Game/Pal/Blueprint/System/Volume/BP_PickMainMeshVolume.BP_PickMainMeshVolume_C:OnAppliedMakeInfo"
local appliedHook = false
local function bindBlueprints()
    if not appliedHook and valid(StaticFindObject(applied)) then
        appliedHook = listen(applied,function(_,param)
            local part = param:get()
            if not valid(part) then return end
            characterChanged(part:GetOwner())
        end)
    end
    if watchSeat then watchSeat() end
    if watchGlider then watchGlider() end
    if not menuEventsReady() then watchMenu() end
end

-- Wait only for an incomplete transition. Completion notifications supersede
-- the wait, including after a slow disk load. A missing pawn at the title
-- screen is handled by the next possession event.
local delays = {25,75,150,300,600,1200,2400,4800}
local function refreshBody(attempt,possessing,slot)
    local prior = slot.current
    if slot == mine then
        local ok,err = pcall(bindBlueprints)
        if not ok then logOnce("bind","Blueprint hooks skipped: "..tostring(err)) end
    elseif peers[slot.id] ~= slot then return end
    updating = true
    local success,pawn,body,incomplete = pcall(update,slot)
    updating = false
    if not success then
        logOnce("update","Update failed: "..tostring(pawn))
        return
    end
    if slot == mine and pawn then
        if shared and (possessing or rosterOwner ~= pawn:GetAddress()) then
            rosterOwner = pawn:GetAddress()
            defer("roster",1,discover)
        end
        if needsRefresh or initialMenuProbe or prior ~= slot.current or not menuEventsReady() then
            refreshMenu(pawn,body,nil)
        end
    elseif slot ~= mine and not pawn and not incomplete then
        peers[slot.id] = nil
    end
    if delays[attempt] and (incomplete or (not pawn and possessing and attempt <= 4)) then
        defer("retry"..slot.key,delays[attempt],function() refreshBody(attempt+1,possessing,slot) end)
    end
end

requestBody = function(possessing,slot)
    if updating or checkingMenu then return end
    slot = slot or mine
    pending["retry"..slot.key] = nil
    slot.possessing = slot.possessing or possessing
    defer("body"..slot.key,1,function()
        local restart = slot.possessing
        slot.possessing = nil
        refreshBody(1,restart,slot)
    end)
end

local function resetWorld()
    pending = {}
    mine.current,mine.launch,mine.possessing,mine.history,preview = nil,nil,nil,nil,nil
    peers,waiting,rosterOwner = {},{},nil
    closeInventory()
    initialMenuProbe = true
end

local function restart(controller)
    if valid(controller) and controller:IsLocalPlayerController() then requestBody(true) end
end
local function localInventory(inventory)
    local pawn = ownedBody()
    if not pawn then return end
    local playerState = pawn:GetController().PlayerState
    if valid(playerState) and same(inventory,playerState:GetInventoryData()) then return pawn end
end

listen("/Script/Engine.PlayerController:ClientRestart",restart)
listen("/Script/Engine.PlayerController:ServerAcknowledgePossession",restart)
for _,name in ipairs({"OnCompleteInitializeParameter","OnRep_CharacterMakeInfo",
                     "SetCharacterMakeInfo_ToAll","CallRespawnDelegate"}) do
    listen("/Script/Pal.PalPlayerCharacter:"..name,characterChanged)
end
if shared then
    listen("/Script/Engine.Pawn:OnRep_PlayerState",function(pawn)
        if typed(pawn,"/Script/Pal.PalPlayerCharacter") then characterChanged(pawn) end
    end)
    listen("/Script/Pal.PalGliderComponent:OnUpdateEquipmentSlot",function(component)
        if valid(component) then characterChanged(component:GetOwner()) end
    end)
end
listen("/Script/Pal.PalPlayerInventoryData:OnUpdateEquipmentSlot",function(inventory)
    if localInventory(inventory) then requestBody() end
end)
if requestEquipment then
    listen("/Script/Pal.PalPlayerInventoryData:OnUpdateLoadoutSlot",function(inventory)
        local pawn = localInventory(inventory)
        if pawn then requestEquipment(pawn,true) end
    end)
    listen("/Script/Pal.PalJetpackGliderComponent:OnWeaponChanged",function(component)
        if not valid(component) then return end
        local pawn = component:GetOwner()
        local slot = slotFor(pawn)
        if slot then requestEquipment(pawn,false,slot) end
    end)
end
if type(RegisterLoadMapPreHook) == "function" then RegisterLoadMapPreHook(resetWorld) end
if type(RegisterLoadMapPostHook) == "function" then
    RegisterLoadMapPostHook(function() requestBody() end)
end
logOnce("start","Started, event-driven local appearance.")
requestBody()
