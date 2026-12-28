-- Generated outfit and head allowlists precede this file. All changes are
-- local visuals. Only explicitly shared routes use the world's player list.
local helpers = require("UEHelpers")
local mine, peers, reported = {key=""}, {}, {}
local private, shared, hasPak = {}, false, false
for _,route in pairs(outfits) do
    if route.pak then hasPak = true else private[route.mesh] = route end
    if route.others == true then shared = true end
end
local function logOnce(key, message)
    if not reported[key] then
        reported[key] = true
        print("[UchinokoLocal] " .. message .. "\n")
    end
end

-- Time only work already being dispatched. A slow call and large bursts
-- are useful to distinguish script stalls from streaming during world entry.
-- No timers, actor names, server addresses or per-event log spam.
local clock, costs = os and os.clock, {}
local function recordCost(name,start,context)
    if not start then return end
    local ms = (clock()-start)*1000
    local c = costs[name] or {calls=0,total=0,peak=0}
    costs[name] = c
    local crossing = (ms>=8 and c.peak<8) or (ms>=50 and c.peak<50)
    c.calls,c.total,c.peak = c.calls+1,c.total+ms,math.max(ms,c.peak)
    if crossing or c.calls==64 or c.calls==512 or c.calls==4096 or (context and c.calls==1) then
        print(string.format("[UchinokoLocal] Timing %s calls=%d total=%.1f ms peak=%.1f ms%s\n",
            name,c.calls,c.total,c.peak,context or ""))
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

-- The part and replication hooks also receive non-player actors. Cache the
-- class test only, never ownership, a pawn or a UE object across callbacks.
local playerClasses = {}
local function playerPawn(pawn)
    if not valid(pawn) then return false end
    local kind = pawn:GetClass()
    if not valid(kind) then return typed(pawn,"/Script/Pal.PalPlayerCharacter") end
    local id,name = kind:GetAddress(),kind:GetFullName()
    local known = playerClasses[id]
    if known and known.name == name then return known.player end
    local class = StaticFindObject("/Script/Pal.PalPlayerCharacter")
    if not valid(class) then return false end
    local player = pawn:IsA(class)
    playerClasses[id] = {name=name, player=player}
    return player
end

-- Vanilla and an overridden outfit have the same path. Confirm the actual
-- material before hiding anything. The field often uses a dynamic instance
-- of the same MI that the inventory displays directly.
local function matchesMaterial(body,route)
    local material = body:GetMaterial(0)
    if not valid(material) then return nil end
    if pathOf(material) == route.material then return true end
    -- Only a missing material warrants a load retry. A resident material
    -- whose class cannot be verified must keep its original head.
    if not route.pak or not typed(material,"/Script/Engine.MaterialInstanceDynamic") then return false end
    return pathOf(material.Parent) == route.material
end

local function ownedBody()
    local view = helpers.GetGameViewportClient()
    if not valid(view) or not valid(view:GetWorld()) then return end
    local controller = helpers.GetGameplayStatics():GetPlayerController(view, 0)
    if not valid(controller) or not controller:IsLocalPlayerController()
        or not typed(controller.Player, "/Script/Engine.LocalPlayer") then return end
    local pawn = controller:K2_GetPawn()
    if not playerPawn(pawn)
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
    if not playerPawn(pawn) or same(pawn,owner)
        or pawn:IsLocallyControlled() or not same(pawn:GetWorld(),owner:GetWorld())
        or not same(pawn.PlayerState,ps) then return end
    local body = pawn.Mesh
    if valid(body) and same(body:GetOwner(),pawn) then return pawn,body end
end

-- Player states often replicate before their pawns. Use their last positions
-- as hints only; check the live roster on every use, including after reorders.
local positions,positionCount = {},0
local function listedState(id)
    local gs,view = helpers.GetGameplayStatics(),helpers.GetGameViewportClient()
    local count = gs:GetNumPlayerStates(view)
    local index = positions[id]
    local ps = index and index < count and gs:GetPlayerState(view,index)
    if valid(ps) and ps:GetAddress() == id then return ps end
    if not index and count == positionCount+1 then
        local last = gs:GetPlayerState(view,count-1)
        if valid(last) and last:GetAddress() == id then
            positions[id],positionCount = count-1,count
            return last
        end
    end
    positions,positionCount = {},count
    local found
    for i=0,count-1 do
        local candidate = gs:GetPlayerState(view,i)
        if valid(candidate) then
            local address = candidate:GetAddress()
            positions[address] = i
            if address == id then found = candidate end
        end
    end
    return found
end

local function bodyFor(slot)
    if slot == mine then return ownedBody() end
    if peers[slot.id] ~= slot then return end
    local owner = ownedBody()
    if not owner then return end
    local ps = listedState(slot.ps)
    if not ps then return end
    local pawn,body = peerBody(owner,ps)
    if pawn and pawn:GetAddress() == slot.id and pawn:GetFullName() == slot.name then
        return pawn,body
    end
end

local function slotFor(pawn,checked)
    if not checked and not playerPawn(pawn) then return end
    if pawn:IsLocallyControlled() then
        local owner,body = ownedBody()
        if same(pawn,owner) then return mine,body end
        return
    end
    local slot = shared and peers[pawn:GetAddress()]
    if slot and slot.name == pawn:GetFullName() and valid(pawn.PlayerState)
        and pawn.PlayerState:GetAddress() == slot.ps then return slot end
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
        local ours = appearance.hidden and appearance.hidden[id] == part:GetAddress()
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
    appearance.hidden = next(hidden) and hidden or nil
    if active and next(hidden) then logOnce("hidden", "Hiding local head parts.") end
end

local function clearMaterials(body,appearance)
    -- A game-driven wardrobe change can already have installed new materials.
    for slot in pairs(appearance.slots) do
        if pathOf(body:GetMaterial(slot)) == appearance.route.material then
            body:SetMaterial(slot, nil)
        end
        appearance.slots[slot] = nil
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

local renderID, readyCapture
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
    renderID,readyCapture = nil,nil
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
        local render = hasPak and menu.WBP_PalPlayerInframeRender
        renderID = valid(render) and render:GetAddress() or nil
        readyCapture = nil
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

local function previewParts(actor)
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
    return parts,model,id
end

local function newPreview(id,actor,model,field,route,original)
    return {id=id, original=original, route=route, slots={},
            actor=actor:GetAddress(), part=model:GetAddress(), field=field:GetAddress(),
            updates=0, scans=0, idle=0, copies=0, peak=0}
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
    local parts,model,id = previewParts(actor)
    if not model then return end
    if preview and preview.id ~= id then preview = nil end

    local field = body:GetSkeletalMeshAsset()
    local route = state and state.route
    if route and pathOf(field) ~= route.mesh then route = nil end
    local current = pathOf(model:GetSkeletalMeshAsset())
    if route and route.pak and current ~= route.mesh then route = nil end
    if route and route.pak then
        -- A previous private swap can still own a material override on this
        -- component. Remove only that override before checking the PAK.
        if preview and not preview.route.pak then clearMaterials(model,preview) end
        local confirmed = matchesMaterial(model,route)
        -- Keep the one pending opening check if no material is ready yet.
        if confirmed == nil and pending.show then needsRefresh = true end
        if not confirmed then route = nil end
    end
    if preview and (route ~= preview.route or current ~= preview.route.mesh) then
        -- If the game already equipped something else, keep its new mesh.
        if not preview.route.pak and current == preview.route.mesh then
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
        if not matchesMaterial(body,route) then return end
        if not route.pak then
            model:SetSkeletalMeshAsset(field)
            if pathOf(model:GetSkeletalMeshAsset()) ~= route.mesh then return end
        end
        preview = newPreview(id,actor,model,field,route,current)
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
    if not route.pak then
        local material = body:GetMaterial(0)
        applyMaterials(model,preview,pathOf(material) == route.material and material or nil)
    end
    if updateFit then updateFit(actor,model,pathOf(model:GetSkeletalMeshAsset()) == route.mesh,true) end
end

-- Optional visual alignment is inserted here by the MO2 exporter.

local function release(body, state)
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

-- On 1.1.1 the inventory creates its camera after Construct. Bind its
-- identity at Initialize, then use the event actor and live owner chain
-- without searching all widgets or keeping references to old UObjects.
local function rememberCapture(render)
    if not widgetID or not valid(render) or render:GetAddress() ~= renderID then return end
    readyCapture = nil
    local pawn = ownedBody()
    if not pawn or not same(render:GetOwningPlayerPawn(),pawn) then return end
    local camera = render.CaptureCamera
    if not typed(camera,sceneClass("BP_PalPlayerCaptureSet_InGame"))
        or not same(camera:GetOwner(),pawn) or not same(camera:GetWorld(),pawn:GetWorld()) then return end
    local child = camera.ChildActor
    if not valid(child) or not same(child:GetOwner(),camera) then return end
    local actor = child.ChildActor
    if not typed(actor,sceneClass("BP_Player_ForUI")) or not same(actor:GetParentActor(),camera)
        or not same(actor:GetWorld(),pawn:GetWorld()) then return end
    readyCapture = {widget=widgetID, pawn=pawn:GetAddress(), camera=camera:GetAddress(),
        actor=actor:GetAddress(), name=actor:GetFullName(), child=child:GetAddress()}
end

local function correctCapture(pawn,actor)
    local check = readyCapture
    if not check or check.widget ~= widgetID or pawn:GetAddress() ~= check.pawn
        or actor:GetAddress() ~= check.actor or actor:GetFullName() ~= check.name
        or not same(actor:GetWorld(),pawn:GetWorld()) then return false end
    local camera = actor:GetParentActor()
    if not valid(camera) or camera:GetAddress() ~= check.camera or not same(camera:GetOwner(),pawn)
        or not same(camera:GetWorld(),pawn:GetWorld()) then return false end
    local child = camera.ChildActor
    return valid(child) and child:GetAddress() == check.child
        and same(child:GetOwner(),camera) and same(child.ChildActor,actor)
end

-- A PAK can already be visible while the field update is still queued.
-- Only change visibility here. The normal pass still handles equipment,
-- material restoration and events that arrived before camera initialization.
local function earlyPreview(actor,pawn,body,latePart)
    if not readyCapture or not pawn or not correctCapture(pawn,actor)
        or not pawn:IsCharacterMakeInfoInitialized() then return end
    local field = body:GetSkeletalMeshAsset()
    local route = outfits[pathOf(field)]
    if not route or not route.pak or not matchesMaterial(body,route) then return end
    if preview and preview.route ~= route then return end
    local parts,model,id = previewParts(actor)
    if not model or pathOf(model:GetSkeletalMeshAsset()) ~= route.mesh
        or not matchesMaterial(model,route) then return end
    if latePart and (not preview or preview.id ~= id) then return end
    if not preview or preview.id ~= id then
        preview = newPreview(id,actor,model,field,route,route.mesh)
    end
    visibility(parts,true,preview)
end

local function finishPreviewPart(actor,param)
    if checkingMenu or not readyCapture or not preview or not preview.route.pak
        or not valid(actor) or actor:GetAddress() ~= preview.actor or not param then return end
    local part = param:get()
    if not valid(part) or part.bHiddenInGame ~= false or not same(part:GetOwner(),actor)
        or not headParts[pathOf(part:GetSkeletalMeshAsset())] then return end
    local pawn,body = ownedBody()
    earlyPreview(actor,pawn,body,true)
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
            and matchesMaterial(model,preview.route) and idleCapture() then
            preview.idle = preview.idle+1
            return
        end
    end
    if not typed(actor,sceneClass("BP_Player_ForUI"))
        or not typed(actor:GetParentActor(),sceneClass("BP_PalPlayerCaptureSet_InGame")) then return end
    if widgetID then pendingDisplay = actor:GetAddress() end
    local pawn,body = ownedBody()
    if readyCapture then
        local ok,err = pcall(earlyPreview,actor,pawn,body,false)
        if not ok then logOnce("early-preview","Inventory visibility deferred: "..tostring(err)) end
    end
    if pawn and state and pawn:GetAddress()==state.pawn and body:GetAddress()==state.body
        and pathOf(body:GetSkeletalMeshAsset()) == state.route.mesh then
        -- Head parts can also arrive without their own notification.
        -- Settle the group once
        -- on the game thread, with a fresh ownership check. Private swaps
        -- still run immediately to avoid showing the vanilla mesh.
        if state.route.pak and widgetID then
            needsRefresh,weaponChanged = true,false
            requestMenu()
        else
            refreshMenu(pawn,body,actor)
        end
    elseif widgetID then
        requestBody()
    end
end

local function menuHook(name,fn)
    if not valid(StaticFindObject(name)) then return false end
    local ok,err = pcall(RegisterHook,name,function(context,...)
        local success,reason = pcall(fn,context:get(),...)
        if not success then logOnce(name,"Inventory event skipped: "..tostring(reason)) end
    end)
    if not ok then logOnce(name,"Inventory hook unavailable: "..tostring(err)) end
    return ok
end

local function onDisplayHead(actor)
    if preview and preview.open and preview.route.pak and valid(actor)
        and actor:GetAddress() == preview.actor then
        needsRefresh,weaponChanged = true,false
        requestMenu()
    end
end

local headHooks = {}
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
    if hasPak then
        local init = sceneClass("WBP_PalPlayerInframeRender")..":Initialize"
        local late = display.."OverrideEquipMaterial"
        headHooks[init] = headHooks[init] or menuHook(init,rememberCapture)
        headHooks[late] = headHooks[late] or menuHook(late,finishPreviewPart)
        for _,name in ipairs({"On Applied Head Mesh Binded","OnAppliedHairMesh_Binded"}) do
            headHooks[name] = headHooks[name] or menuHook(display..name,onDisplayHead)
        end
    end
    closeHook = closeHook or menuHook(menuClass..":Destruct",function(menu)
        if valid(menu) and menu:GetAddress() == widgetID then
            closeInventory()
            requestBody()
        end
    end)
    actorEndHook = actorEndHook or menuHook(display.."ReceiveEndPlay",function(actor)
        if readyCapture and valid(actor) and actor:GetAddress() == readyCapture.actor then readyCapture = nil end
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
        state,slot.current,slot.launch,slot.hidden = nil,nil,nil,nil
    end
    -- The default spawn mesh may belong to another outfit or sex.
    if not pawn:IsCharacterMakeInfoInitialized() then return nil,nil,true end
    local current = pathOf(body:GetSkeletalMeshAsset())
    if not current then return nil,nil,true end
    local route = outfits[current] or private[current]
    local busy = body:IsApplyingMakeInfo()
    if slot == mine then
        logOnce("owner", "Confirmed owning player and body.")
    elseif not (route and route.others == true) then
        if not busy and not state and not slot.hidden then return pawn,body end
        route = nil
    end
    if busy then
        -- In 1.1.1 the final mesh notification can precede the end of the
        -- appearance update. Only visibility may change during this window.
        if route and route.pak then
            if matchesMaterial(body,route) then visibility(components(pawn,body),true,slot) end
        elseif slot.hidden and (not state or state.route.pak) then
            visibility(components(pawn,body),false,slot)
        end
        return nil,nil,true
    end
    local waitingMaterial = false
    if route and route.pak then
        if state and not state.route.pak then clearMaterials(body,state) end
        local confirmed = matchesMaterial(body,route)
        if not confirmed then
            waitingMaterial = confirmed == nil
            if not waitingMaterial then
                logOnce("mismatch-"..current, "Outfit material not confirmed, keeping head parts: "..current)
            end
            route = nil
        end
    end
    if not route and not waitingMaterial then logOnce("vanilla", "No matching outfit. Keeping the original model.") end
    local leaving = state and (route ~= state.route or current ~= state.route.mesh)
    if updateFit and (not state or leaving) then
        updateFit(pawn,body,false,false,false,slot)
    end
    if not state and not route and not slot.hidden then return pawn,body,waitingMaterial end
    local parts = components(pawn, body)
    if slot.hidden and (not state or leaving) and not (route and route.pak) then
        visibility(parts,false,slot)
    end
    if leaving then
        release(body, state)
        state,slot.current = nil,nil
    end
    if not route then return pawn,body,waitingMaterial end

    local entering,material = not state,nil
    if entering and not route.pak then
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
    end
    if entering then
        state = { id = id, pawn = pawn:GetAddress(), body = body:GetAddress(),
                  route = route, slots = {} }
        slot.current = state
        local label = slot == mine and "Selected " or "Selected for another player "
        logOnce(label .. route.mesh, label .. route.mesh)
    end

    visibility(parts, true, slot)
    local painted = route.pak or applyMaterials(body,state,material)
    if route.layer then
        local start = clock and clock()
        state.layer = nil
        link(body,route,state)
        recordCost("layer",start)
    end
    if updateFit then
        local start = clock and clock()
        updateFit(pawn,body,pathOf(body:GetSkeletalMeshAsset()) == state.route.mesh,false,entering,slot)
        recordCost("equipment",start)
    end
    return pawn,body,not painted or (route.layer and not state.layer)
end

if type(RegisterHook) ~= "function" or type(ExecuteInGameThreadWithDelay) ~= "function" then
    logOnce("api","UE4SS hooks and delayed game-thread callbacks are required. No changes made.")
    return
end

local updating = false
local function listen(path,fn)
    local event = path:match("([^:]+)$")
    local ok,err = pcall(RegisterHook,path,function(context,...)
        if updating or checkingMenu then return end
        local start = clock and clock()
        local success,reason = pcall(fn,context:get(),...)
        recordCost(event,start)
        if not success then logOnce(path,"Event skipped: "..tostring(reason)) end
    end)
    if not ok then logOnce(path,"Event unavailable: "..path.." "..tostring(err)) end
    return ok
end

-- Discover existing players on possession and newcomers on their first
-- notification. A pre-replication event gets a finite grace period.
local rosterOwner, waiting = nil, {}
local function peerSlot(pawn,ps)
    local id,name = pawn:GetAddress(),pawn:GetFullName()
    local slot = peers[id]
    if slot and slot.ps == ps:GetAddress() and slot.name == name then return slot end
    return {key="/"..id, id=id, name=name, ps=ps:GetAddress()}
end

local function earlyHead(pawn,body,slot,isBody)
    if not pawn:IsCharacterMakeInfoInitialized() then return end
    local mesh = body:GetSkeletalMeshAsset()
    local route = outfits[pathOf(mesh)]
    if slot ~= mine and route and not route.others then route = nil end
    if route and route.pak and route.others and matchesMaterial(body,route) then
        visibility(components(pawn,body),true,slot)
    elseif slot.hidden and isBody and (not slot.current or slot.current.route.pak)
        and not route and valid(mesh) then
        visibility(components(pawn,body),false,slot)
    end
end

local function discover()
    local start = clock and clock()
    local owner = ownedBody()
    if not owner then return end
    local gs,view = helpers.GetGameplayStatics(),helpers.GetGameViewportClient()
    local found,indices,visible = {},{},0
    local count = gs:GetNumPlayerStates(view)
    for i=0,count-1 do
        local ps = gs:GetPlayerState(view,i)
        if valid(ps) then indices[ps:GetAddress()] = i end
        local pawn,body = peerBody(owner,ps)
        if pawn then
            visible = visible+1
            local slot = peerSlot(pawn,ps)
            local id = slot.id
            found[id] = slot
            if peers[id] ~= slot or waiting[id] then
                -- The completion may have preceded local possession. Don't
                -- make a visible head wait behind another player's animation.
                if hasPak then
                    local ok,err = pcall(earlyHead,pawn,body,slot,true)
                    if not ok then logOnce("early-roster","Head visibility deferred: "..tostring(err)) end
                end
                requestBody(false,slot)
            end
            waiting[id] = nil
        end
    end
    peers,positions,positionCount = found,indices,count
    for id,left in pairs(waiting) do
        if left <= 1 then waiting[id] = nil else waiting[id] = left-1 end
    end
    if next(waiting) then defer("roster",250,discover) end
    recordCost("roster",start," states="..count.." peers="..visible)
end

-- A PAK body is on screen before the next game-thread job. Only hide
-- allowlisted parts once both the actual body and its material match.
local function onPartApplied(pawn,part,slot,body)
    local isBody = same(part,pawn.Mesh)
    if not slot and isBody and not pawn:IsLocallyControlled() and pawn:IsCharacterMakeInfoInitialized() then
        -- Completion can beat the queued roster update. Never write to a
        -- pawn which is not yet listed in this player's world.
        local candidate = outfits[pathOf(part:GetSkeletalMeshAsset())]
        if candidate and candidate.pak and candidate.others and matchesMaterial(part,candidate) then
            local owner,ps = ownedBody(),pawn.PlayerState
            if owner and same(peerBody(owner,ps),pawn) and same(listedState(ps:GetAddress()),ps) then
                -- Only this actor needs synchronous work. Other players may
                -- still be streaming in and get their own completion events.
                slot = peerSlot(pawn,ps)
                peers[slot.id],waiting[slot.id],body = slot,nil,part
            end
        end
    end
    if not slot then return end
    if not isBody and (part.bHiddenInGame ~= false or not headParts[pathOf(part:GetSkeletalMeshAsset())]) then return end
    if not body then
        local owner,target = bodyFor(slot)
        if not same(owner,pawn) then return end
        body = target
    end
    earlyHead(pawn,body,slot,isBody)
    return slot
end

local function appearanceEvent(pawn,part)
    if not playerPawn(pawn) then return end
    local slot,body = slotFor(pawn,true)
    if part and hasPak then
        local ok,result = pcall(onPartApplied,pawn,part,slot,body)
        if ok then slot = result or slot
        else logOnce("early-body","Head visibility deferred: "..tostring(result)) end
    end
    if slot then
        requestBody(false,slot)
    elseif shared and not pawn:IsLocallyControlled() then
        local id = pawn:GetAddress()
        if not waiting[id] then
            waiting[id] = 5
            defer("arrival",1,function() if next(waiting) then discover() end end)
        end
    end
end
local function characterChanged(pawn)
    appearanceEvent(pawn)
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
            appearanceEvent(part:GetOwner(),part)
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
local refreshBody
-- Loading a populated area can deliver many completed avatars together.
-- Head visibility is already handled in the event. Limit the remaining
-- component, animation and equipment work, including delayed retries.
local peerJobs = {first=1,last=0}
local function runPeers()
    local queue = peerJobs
    local start = os and os.clock and os.clock()
    for _=1,4 do
        local i = queue.first
        local slot = queue[i]
        queue[i],queue.first = nil,i+1
        local attempt = slot.queued
        slot.queued = nil
        refreshBody(attempt,false,slot)
        if queue ~= peerJobs then return end
        if queue.first > queue.last then
            peerJobs = {first=1,last=0}
            return
        end
        if start and os.clock()-start >= 0.002 then break end
    end
    defer("peers",16,runPeers)
end

local function queuePeer(slot,attempt)
    if not slot.queued then
        peerJobs.last = peerJobs.last+1
        peerJobs[peerJobs.last] = slot
    end
    slot.queued = attempt
    defer("peers",1,runPeers)
end

refreshBody = function(attempt,possessing,slot)
    local prior = slot.current
    if slot == mine then
        local start = clock and clock()
        local ok,err = pcall(bindBlueprints)
        recordCost("bind",start)
        if not ok then logOnce("bind","Blueprint hooks skipped: "..tostring(err)) end
    elseif peers[slot.id] ~= slot then return end
    updating = true
    local start = clock and clock()
    local success,pawn,body,incomplete = pcall(update,slot)
    updating = false
    recordCost(slot == mine and "self" or "peer",start)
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
        defer("retry"..slot.key,delays[attempt],function()
            if slot == mine then refreshBody(attempt+1,possessing,slot)
            elseif peers[slot.id] == slot then queuePeer(slot,attempt+1) end
        end)
    end
end

requestBody = function(possessing,slot)
    if updating or checkingMenu then return end
    slot = slot or mine
    pending["retry"..slot.key] = nil
    if slot ~= mine then return queuePeer(slot,1) end
    slot.possessing = slot.possessing or possessing
    defer("body"..slot.key,1,function()
        local restart = slot.possessing
        slot.possessing = nil
        refreshBody(1,restart,slot)
    end)
end

local function resetWorld()
    pending = {}
    costs = {}
    mine.current,mine.launch,mine.possessing,mine.history,mine.hidden,preview = nil,nil,nil,nil,nil,nil
    peers,waiting,rosterOwner = {},{},nil
    positions,positionCount,playerClasses = {},0,{}
    peerJobs = {first=1,last=0}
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
    listen("/Script/Engine.Pawn:OnRep_PlayerState",characterChanged)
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
