-- Appended to local_avatar_mock.lua. A character creator can have the same
-- display actor class. Only the local inventory widget owns our camera.
function exerciseInventory(source, original, replacement, mat, layer, headName, hairName, helmet, weaponScale, late)
    local pak = original == replacement
    selected = engine(original, "SkeletalMesh")
    local target = pak and selected or engine(replacement, "SkeletalMesh")
    local material = engine(mat, "MaterialInstanceConstant")
    if layer then engine(layer, "AnimBlueprintGeneratedClass") end
    unselected = engine("/Game/Pal/Other.Other", "SkeletalMesh")
    head, hair, gear = engine(headName,"SkeletalMesh"), engine(hairName,"SkeletalMesh"), engine(helmet,"SkeletalMesh")
    other = engine("/Game/Pal/Other.MI","MaterialInstanceConstant")
    player = actor("self",true)
    local peer = actor("peer",false)
    controller = player.controller
    local scene = "/Game/Pal/Blueprint/UI/SceneCaptureWidget/"
    local function cls(name)
        local path = scene..name.."."..name.."_C"
        engine(path, "Class")
        return path
    end
    local c = cls("BP_PalPlayerCaptureSet_InGame")
    local make = cls("BP_PalPlayerCaptureSet_CharacterMake")
    local panel = cls("WBP_PalPlayerInframeRender")
    local ui = cls("BP_Player_ForUI")
    local inventory = "/Game/Pal/Blueprint/UI/UserInterface/MainMenu/InventoryEquipment/WBP_InventoryEquipment.WBP_InventoryEquipment_C"
    engine(inventory, "Class")
    local function menu(name, pawn, kind)
        local w, r = object(name,inventory), object(name..".Render",panel)
        local camera = object(name..".Camera",kind)
        local child = engine(name..".Child","ChildActorComponent")
        local model = actor(name..".Display",false)
        w.WBP_PalPlayerInframeRender, r.CaptureCamera = r,camera
        camera.ChildActor, child.ChildActor = child,model
        model.class, model.camera, model.tableList = ui,camera,"wrapped"
        function w:GetOwningPlayerPawn() return pawn end
        function w:IsVisible() return not self.closed end
        function r:IsVisible() return true end
        function r:GetOwningPlayerPawn() return pawn end
        function camera:GetOwner() return pawn end
        function camera:GetWorld() return world end
        function child:GetOwner() return camera end
        function model:GetParentActor() return self.camera end
        for i,part in ipairs(model.parts) do
            function part:GetFName()
                return {ToString=function() return i==1 and "SkeletalMesh" or part.name end}
            end
        end
        return w,model,camera
    end
    local w,model,camera = menu("/Transient.Inventory",player,c)
    model.SkeletalMesh = model.Mesh
    local foreign,notOurs = menu("/Transient.Other",peer,c)
    local creator,creation = menu("/Transient.Creator",player,make)
    -- The capture actor owns its own crossbow. It must not receive seat offsets.
    local class = "/Script/Pal.PalWeaponBase"
    engine(class,"Class")
    local gun = object("inventory gun",class)
    local root = engine("inventory gun root","SceneComponent")
    local bow = engine("/Game/Pal/Model/Weapon/Bowgun/SK_Weapon_Bowgun_001/SK_Weapon_Bowgun_001.SK_Weapon_Bowgun_001","SkeletalMesh")
    local visual = mesh(gun,"Weapon",bow)
    function gun:K2_GetRootComponent() return root end
    function gun:GetAttachParentActor() return model end
    function gun:K2_GetComponentsByClass() return {visual} end
    function root:GetOwner() return gun end
    function root:GetAttachParent() return model.Mesh end
    function root:GetAttachSocketName() return {ToString=function() return "Socket_Weapon_R" end} end
    function visual:GetAttachParent() return root end
    function visual:GetFName() return {ToString=function() return "Weapon" end} end
    visual.RelativeScale3D = {X=1,Y=1,Z=1}
    function visual:SetRelativeScale3D(s) self.RelativeScale3D=s end
    function model:GetComponentByClass() return self.Mesh end
    function model.Mesh:GetNumChildrenComponents() return 1 end
    function model.Mesh:GetChildComponent(i) assert(i==0) return root end
    function player.Mesh:GetNumChildrenComponents() return 0 end
    function player.Mesh:GetAttachParent() return nil end
    function player:K2_GetRootComponent() return nil end
    local open,scans,worldScans,partScans = false,0,0,0
    local collect = model.K2_GetComponentsByClass
    function model:K2_GetComponentsByClass(class)
        partScans = partScans+1
        return collect(self,class)
    end
    function stats:GetActorOfClass(owner,kind)
        worldScans = worldScans+1
        assert(owner==player and kind.name==c)
        if open then return camera end
    end
    function FindAllOf(name)
        assert(name=="WBP_InventoryEquipment_C")
        scans = scans + 1
        return {creator,foreign,w}
    end
    local callback,constructed,closed,actorEnd,copied
    local onHead,onHair=ui..":On Applied Head Mesh Binded",ui..":OnAppliedHairMesh_Binded"
    local onInit,onPart=panel..":Initialize",ui..":OverrideEquipMaterial"
    if pak then
        engine(onInit,"Function")
        engine(onPart,"Function")
        engine(onHead,"Function")
        engine(onHair,"Function")
        function stats:GetNumPlayerStates() return 0 end
        player.Mesh.mat=material
        player.parts[4].bHiddenInGame=true
        function player.Mesh:SetMaterial() EXPECT.failures=EXPECT.failures+1 end
        function model.Mesh:SetMaterial() EXPECT.failures=EXPECT.failures+1 end
        missing[original],missing[mat]=true,true
    end
    if weaponScale then
        local trigger = ui..":OnAppliedBodyMesh_Binded"
        engine(trigger,"Function")
        engine(inventory..":Construct","Function")
        engine(inventory..":Destruct","Function")
        engine(ui..":ReceiveEndPlay","Function")
        engine(ui..":CopyWeapon","Function")
        function RegisterHook(name,fn)
            if name:sub(1,8)=="/Script/" then return bind(name,fn) end
            if name==onHead or name==onHair or name==onInit or name==onPart then return bind(name,fn) end
            if name==inventory..":Construct" then constructed=fn return end
            if name==inventory..":Destruct" then closed=fn return end
            if name==ui..":ReceiveEndPlay" then actorEnd=fn return end
            if name==ui..":CopyWeapon" then copied=fn return end
            assert(name==trigger and not callback)
            callback=fn
        end
    end
    assert(load(source))()
    if pak then
        tick(2)
        check(player,true,true,true)
        open,EXPECT.preview=true,model
        local function obj(o) return {get=function() return o end} end
        constructed(obj(w))
        notify(onInit,w.WBP_PalPlayerInframeRender)
        callback(obj(model))
        advance(2)
        check(model,false,false,false)
        model.Mesh.mat=material
        -- Neither an unrelated render nor a stale camera can grant access.
        notify(onInit,foreign.WBP_PalPlayerInframeRender)
        local owned=camera.GetOwner
        function camera:GetOwner() return peer end
        callback(obj(model))
        check(model,false,false,false)
        camera.GetOwner=owned
        model.parts[4].asset=nil
        local searches=scans
        callback(obj(model))
        check(model,true,true,false)
        -- The helmet is created after the body, still in this frame.
        model.parts[4].asset=gear
        local latePart=assert(signals[onPart])
        latePart(obj(creation),obj(creation.parts[4]))
        latePart(obj(model),obj(notOurs.parts[4]))
        check(model,true,true,false)
        latePart(obj(model),obj(model.parts[4]))
        check(model,true,true,true)
        assert(scans==searches,"immediate visibility must not search for a widget")
        tick(2)
        check(model,true,true,true)
        assert(visual.RelativeScale3D.X==weaponScale)
        local before=partScans
        for _=1,100 do callback(obj(model)) end
        tick(10)
        assert(partScans==before and #jobs==0,"repeated PAK events must stay idle")
        model.parts[2].bHiddenInGame,model.parts[3].bHiddenInGame=false,false
        notify(onHead,creation)
        notify(onHair,notOurs)
        assert(#jobs==0)
        notify(onHead,model)
        notify(onHair,model)
        -- Gear can arrive at the end of the same frame without another
        -- notification (1.1.1). The queued pass must see it as well.
        model.parts[4].bHiddenInGame=false
        assert(#jobs==1)
        tick(1)
        check(model,true,true,true)
        model.Mesh.mat=other
        callback(obj(model))
        tick(1)
        check(model,false,false,false)
        assert(visual.RelativeScale3D.X==1 and model.Mesh.mat==other)
        model.Mesh.mat=material
        callback(obj(model))
        check(model,true,true,true)
        tick(1)
        check(model,true,true,true)
        player.Mesh.asset,player.Mesh.mat=unselected,other
        changed()
        check(player,false,false,true)
        check(model,false,false,false)
        check(creation,false,false,false)
        check(notOurs,false,false,false)
        assert(EXPECT.failures==0 and EXPECT.swaps==0 and player.Mesh.mat==other and model.Mesh.mat==material)
        closed(obj(w))
        player.Mesh.asset,player.Mesh.mat=selected,material
        latePart(obj(model),obj(model.parts[4]))
        check(model,false,false,false)
        return EXPECT.loops
    end
    if late then
        -- A menu can already be open when its class first becomes hookable.
        open,EXPECT.preview = true,model
        tick(3)
        assert(model.Mesh.asset==target and scans==1, "late binding missed an open menu")
        w.closed,open=true,false
        closed({get=function() return w end})
        local old = worldScans
        tick(30)
        assert(worldScans==old, "closed menu resumed periodic world searches")
        return EXPECT.loops
    end
    tick(10)
    assert(player.Mesh.asset==target and scans==0, "no inventory")
    open,w.closed = true,true
    tick(6)
    assert(model.Mesh.asset==selected)
    w.closed,model.Mesh.asset = false,unselected
    tick(6)
    assert(model.Mesh.asset==unselected, "unmatched preview")
    model.Mesh.asset,model.world = selected,engine("other world","World")
    tick(6)
    assert(model.Mesh.asset==selected)
    model.world,model.camera = world,nil
    tick(6)
    assert(model.Mesh.asset==selected, "unrelated actor")
    model.camera,EXPECT.preview = camera,model
    model.Mesh.reject = true
    tick(6)
    check(model,false,false,false)
    model.Mesh.reject = false
    if weaponScale then
        assert(callback and constructed)
        constructed({get=function() return foreign end})
        local function trigger(o) callback({get=function() return o end}) end
        trigger(creation)
        trigger(notOurs)
        assert(model.Mesh.asset==selected and notOurs.Mesh.asset==selected and creation.Mesh.asset==selected)
        w.closed = true
        constructed({get=function() return w end})
        local count = scans
        trigger(model)
        assert(scans == count, "no global search after widget construction")
        assert(model.Mesh.asset==target,"swap before first visible capture without timer tick")
        w.closed = false
    end
    if not weaponScale then changed(1) end
    tick(3)
    local selfLists,owners = 0,0
    local playerParts,playerOwner = player.K2_GetComponentsByClass,stats.GetPlayerController
    function player:K2_GetComponentsByClass(t)
        selfLists=selfLists+1
        return playerParts(self,t)
    end
    function stats:GetPlayerController(v,n)
        owners=owners+1
        return playerOwner(self,v,n)
    end
    local start,actors,parts = scans,worldScans,partScans
    local find,lookups = StaticFindObject,0
    function StaticFindObject(name) lookups = lookups+1 return find(name) end
    tick(20)
    assert(scans==start and actors==worldScans and partScans==parts and selfLists==0,"stable inventory must not walk parts")
    assert(owners==0 and #jobs==0,"idle inventory must do no work")
    if weaponScale then
        assert(closed and actorEnd and copied)
        assert(lookups==0, "no global object lookups during steady capture")
        local function obj(o) return {get=function() return o end} end
        local before = EXPECT.writes
        for _=1,200 do
            callback(obj(model))
            tick()
        end
        assert(lookups==0 and EXPECT.writes==before and partScans==parts and selfLists==0,
               "repeated notifications must not trigger lookups or reapply the same model")
        -- In 1.1.1 the reflected property can be a TrivialObject. Verify
        -- the component shortcut against the known preview in that case.
        model.SkeletalMesh = {IsValid=function() return false end}
        callback(obj(model))
        assert(EXPECT.writes==before and partScans==parts and not next(jobs))
        -- On a transient lookup miss the old timer scanned the whole world
        -- and every inventory widget once every 2 seconds.
        missing[w.name],missing[model.Mesh.name] = true,true
        closed(obj(foreign))
        actorEnd(obj(notOurs))
        tick(60)
        assert(worldScans==actors and scans==start and partScans==parts and selfLists==0)
        missing[w.name],missing[model.Mesh.name] = nil,nil
        visual.RelativeScale3D = {X=1,Y=1,Z=1}
        copied(obj(model))
        tick(2)
        assert(visual.RelativeScale3D.X == weaponScale and partScans==parts and selfLists==0,
               "new weapon applied without rebuilding either body")
        model.Mesh.asset,model.Mesh.mat = selected,nil
        callback(obj(model))
        assert(model.Mesh.asset==target and model.Mesh.mat==material and partScans>parts, "real change reapplied")
        w.closed,open = true,false
        closed(obj(w))
        local checks = selfLists
        tick(3)
        assert(selfLists>checks,"resume world updates on close")
        w.closed,open = false,true
        constructed(obj(w))
        callback(obj(model))
        tick(2)
        checks = selfLists
        tick(3)
        assert(selfLists==checks, "quiet after reopening")
        actorEnd(obj(model))
        w.closed,open = true,false
        tick(2)
        assert(selfLists>checks,"resume on actor end even without widget close")
        -- Open while wearing an unmatched outfit, equip the selected
        -- armour in the same menu, then take it off. The inventory actor's
        -- change can arrive before the field outfit event arrives.
        player.Mesh.asset,model.Mesh.asset,model.Mesh.mat = unselected,unselected,nil
        changed(2)
        w.closed,open = false,true
        constructed(obj(w))
        callback(obj(model))
        tick(2)
        player.Mesh.asset,model.Mesh.asset = selected,selected
        callback(obj(model))
        tick(3)
        assert(player.Mesh.asset == target and model.Mesh.asset == target)
        local prior = lookups
        tick(40)
        assert(lookups == prior, "no periodic searches after equipping inside the menu")
        player.Mesh.asset,model.Mesh.asset = unselected,unselected
        callback(obj(model))
        tick(2)
        assert(model.Mesh.asset == unselected and not model.Mesh.mat, "unequip in same inventory")
        closed(obj(w))
        actorEnd(obj(model))
        w.closed,open = true,false
        player.Mesh.asset = selected
        changed(2)
        -- The game creates a fresh preview on the next open.
        model.Mesh.asset,model.Mesh.mat = selected,nil
        model.parts[2].bHiddenInGame,model.parts[3].bHiddenInGame,model.parts[4].bHiddenInGame = false,false,false
        visual.RelativeScale3D = {X=1,Y=1,Z=1}
        w.closed,open = false,true
        constructed(obj(w))
        callback(obj(model))
        tick(2)
    end
    assert(model.Mesh.asset==target and model.Mesh.mat==material, "inventory avatar")
    check(model,true,true,true)
    assert(visual.RelativeScale3D.X == (weaponScale or 1), "inventory crossbow size")
    assert(not model.Mesh.layer and not model.Mesh.RelativeLocation and not model.Mesh.RelativeScale3D)
    player.Mesh.asset = unselected
    changed(2)
    assert(model.Mesh.asset==selected and not model.Mesh.mat, "restore original UI")
    assert(visual.RelativeScale3D.X == 1, "inventory crossbow restored")
    check(model,false,false,false)
    player.Mesh.asset = selected
    changed(2)
    assert(model.Mesh.asset==target)
    model.Mesh.asset,model.Mesh.mat = unselected,other
    if callback then callback({get=function() return model end}) else changed() end
    tick(3)
    assert(model.Mesh.asset==unselected and model.Mesh.mat==other, "preserve new UI outfit")
    check(model,false,false,false)
    model.Mesh.asset = selected
    if callback then callback({get=function() return model end}) else changed() end
    tick(2)
    assert(model.Mesh.asset==target)
    open = false
    w.closed = true
    player.Mesh.asset = unselected
    changed(5)
    open,w.closed = true,false
    if constructed then constructed({get=function() return w end}) else changed() end
    tick(5)
    assert(model.Mesh.asset==selected)
    check(model,false,false,false)
    check(notOurs,false,false,false)
    check(creation,false,false,false)
    assert(notOurs.Mesh.asset==selected and creation.Mesh.asset==selected)
    assert(peer.Mesh.asset==selected and EXPECT.failures==0)
    return EXPECT.loops
end
