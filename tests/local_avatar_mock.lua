-- Mock engine for the generated client mod. Run with Lua 5.4 / lupa, no game.
local EXPECT = { loops = 0, writes = 0, swaps = 0, failures = 0 }
local objects, nextID = {}, 100
local function object(name, class)
    nextID = nextID + 1
    local o = { address = nextID, name = name, class = class, valid = true }
    function o:IsValid() return self.valid end
    function o:GetAddress() return self.address end
    function o:GetFullName() return self.class .. " " .. self.name end
    function o:IsA(t) return self.class == t.name end
    function o:GetClass() return objects[self.class] end
    objects[name] = o
    return o
end
local function engine(name, class)
    return object(name, "/Script/Engine." .. class)
end
for _, class in ipairs({"LocalPlayer", "SkeletalMesh", "MaterialInstanceConstant",
        "SkeletalMeshComponent", "AnimBlueprintGeneratedClass"}) do
    engine("/Script/Engine." .. class, "Class")
end
engine("/Script/Pal.PalPlayerCharacter", "Class")
local missing = {}
function StaticFindObject(name)
    if not missing[name] then return objects[name] end
end
local registry = engine("/Script/AssetRegistry.Default__AssetRegistryHelpers", "Registry")
function registry:GetAsset(data)
    return StaticFindObject(data.PackageName .. "." .. data.AssetName)
end
-- Simulated game-thread queue. Advancing time alone never emits an event.
local clock, jobs, signals = 0, {}, {}
local function delayed(ms,fn)
    assert(ms > 0)
    jobs[#jobs+1]={at=clock+ms,fn=fn}
    return #jobs
end
ExecuteInGameThreadWithDelay = delayed
function LoopInGameThreadWithDelay() error("No permanent polling in the generated mod") end
local function bind(name,fn)
    assert(not signals[name],"duplicate hook "..name)
    signals[name]=fn
end
RegisterHook = bind
function RegisterLoadMapPreHook(fn) bind("preMap",fn) end
function RegisterLoadMapPostHook(fn) bind("postMap",fn) end
local function advance(ms)
    local untilMs=clock+ms
    local steps=0
    while true do
        local pos
        for k,job in ipairs(jobs) do
            if job.at<=untilMs and (not pos or job.at<jobs[pos].at) then pos=k end
        end
        if not pos then break end
        local pending=table.remove(jobs,pos)
        clock=pending.at
        steps=steps+1
        assert(steps<250, "unbounded work after event")
        pending.fn()
    end
    clock=untilMs
    assert(EXPECT.failures==0)
end
local function notify(name,actor)
    local fn=assert(signals[name],name)
    fn({get=function() return actor end})
end
local world, view = engine("world", "World"), engine("view", "Viewport")
function view:GetWorld() return world end
local selected, second, unselected, opposite = nil, nil, nil, nil
local head, hair, gear, other
local player, controller
local function written(o)
    if not controller.isLocal or not player.isLocal or (o.owner ~= player and o.owner ~= EXPECT.preview
        and not (EXPECT.allowed and EXPECT.allowed[o.owner])) then
        EXPECT.failures = EXPECT.failures + 1
    end
    EXPECT.writes = EXPECT.writes + 1
end
local function mesh(actor, key, asset)
    local part = engine(actor.name .. "." .. key, "SkeletalMeshComponent")
    part.owner, part.asset, part.bHiddenInGame = actor, asset, false
    function part:GetOwner() return self.owner end
    function part:GetSkeletalMeshAsset() return self.asset end
    function part:SetSkeletalMeshAsset(value)
        written(self)
        if not self.reject then self.asset = value end
        EXPECT.swaps = EXPECT.swaps + 1
    end
    function part:SetHiddenInGame(value, propagate)
        written(self)
        assert(propagate == false)
        self.bHiddenInGame = value
    end
    function part:GetNumMaterials() return 1 end
    function part:GetMaterial(i) assert(i == 0) return self.mat end
    function part:SetMaterial(i, m) written(self) assert(i == 0) self.mat = m end
    function part:GetAnimInstance() return self end
    function part:GetLinkedAnimLayerInstanceByClass(layer)
        if layer == self.layer then return self end
    end
    function part:LinkAnimClassLayers(value) written(self) self.layer = value end
    function part:UnlinkAnimClassLayers(layer)
        written(self)
        assert(layer == self.layer)
        self.layer = nil
    end
    return part
end
local function actor(name, mine)
    local a = object(name, "/Script/Pal.PalPlayerCharacter")
    a.isLocal, a.world = mine, world
    a.Mesh = mesh(a, "Body", selected)
    a.parts = {a.Mesh, mesh(a, "Head", head), mesh(a, "Hair", hair),
               mesh(a, "Gear", gear), mesh(a, "Accessory", other)}
    function a:GetWorld() return self.world end
    function a:GetController() return self.controller end
    function a:IsLocallyControlled() return self.isLocal end
    function a:IsCharacterMakeInfoInitialized() return not self.initializing end
    function a.Mesh:IsApplyingMakeInfo() return self.loading end
    function a:K2_GetComponentsByClass(class)
        if self.tableList == "wrapped" then
            -- UE4SS c838a8ac returns a plain table of RemoteUnrealParam.
            local wrapped = {}
            for i, part in ipairs(self.parts) do
                wrapped[i] = {get = function() return part end}
            end
            return wrapped
        end
        if self.tableList then return self.parts end
        local parts = self.parts
        return {ForEach = function(_, callback)
            for i, part in ipairs(parts) do callback(i, {get = function() return part end}) end
        end}
    end
    local c = engine("controller" .. name, "PlayerController")
    c.isLocal, c.Player, c.pawn = mine, engine("user" .. name, "LocalPlayer"), a
    function c:IsLocalPlayerController() return self.isLocal end
    function c:K2_GetPawn() return self.pawn end
    c.PlayerState = engine("state" .. name, "PlayerState")
    c.inventory = object("bag" .. name,"/Script/Pal.PalPlayerInventoryData")
    function c.PlayerState:GetInventoryData() return c.inventory end
    a.controller = c
    return a
end
local stats = {}
function stats:GetPlayerController(v, n)
    assert(v == view and n == 0)
    return controller
end
package.loaded["UEHelpers"] = {
    GetGameplayStatics = function() return stats end,
    GetGameViewportClient = function() return view end,
    FindOrAddFName = function(s) return s end
}
local function tick(n)
    advance((n or 1)*200)
    EXPECT.loops = EXPECT.loops+(n or 1)
end
local function restart(n)
    notify("/Script/Engine.PlayerController:ClientRestart",controller)
    tick(n)
end
local function changed(n)
    notify("/Script/Pal.PalPlayerInventoryData:OnUpdateEquipmentSlot",controller.inventory)
    tick(n)
end
local function check(actor, h, a, g)
    assert(actor.parts[2].bHiddenInGame == h and actor.parts[3].bHiddenInGame == a
           and actor.parts[4].bHiddenInGame == g and not actor.parts[5].bHiddenInGame)
end
function exercise(source, one, two, skip, male, headpath, hairpath, gearpath,
                  privateOne, privateTwo, mi, miTwo, layer, wrapped)
    selected = engine(one, "SkeletalMesh")
    second = engine(two, "SkeletalMesh")
    unselected = engine(skip, "SkeletalMesh")
    opposite = engine(male, "SkeletalMesh")
    head, hair, gear = engine(headpath, "SkeletalMesh"), engine(hairpath, "SkeletalMesh"), engine(gearpath, "SkeletalMesh")
    other = engine("/Game/Other/SK_Player_Hair001.SK_Player_Hair001", "SkeletalMesh")
    local target = engine(privateOne, "SkeletalMesh")
    local targetTwo = engine(privateTwo, "SkeletalMesh")
    local mat = engine(mi, "MaterialInstanceConstant")
    local matTwo = engine(miTwo, "MaterialInstanceConstant")
    local abp = engine(layer, "AnimBlueprintGeneratedClass")
    local peer = actor("remote", false)
    player = actor("self", true)
    player.tableList = wrapped and "wrapped" or nil
    player.parts[6] = peer.parts[2] -- deliberately foreign component in list
    controller = peer.controller
    assert(load(source))()
    changed()
    assert(EXPECT.writes == 0)
    controller = player.controller
    controller.Player.valid = false
    changed()
    controller.Player.valid = true
    controller.pawn = peer
    changed()
    controller.pawn = player
    player.world = peer
    changed()
    player.world = world
    player.Mesh.owner = peer
    changed()
    player.Mesh.owner = player
    player.Mesh.asset = opposite
    changed()
    assert(EXPECT.writes == 0)
    player.Mesh.asset = selected
    missing[privateOne] = true
    changed()
    assert(EXPECT.writes == 0)
    player.Mesh.reject = true
    missing[privateOne] = false
    changed(25)
    check(player, false, false, false)
    assert(player.Mesh.asset == selected)
    player.Mesh.reject = false
    player.parts[3].bHiddenInGame = true -- already hidden by game
    changed(25)
    assert(player.Mesh.asset == target and player.Mesh.mat == mat and player.Mesh.layer == abp)
    check(player, true, true, true)
    local writes = EXPECT.writes
    tick(20)
    assert(EXPECT.writes == writes)
    player.parts[4].bHiddenInGame = false
    player.Mesh.layer = nil
    changed(5)
    assert(player.Mesh.layer == abp)
    check(player, true, true, true)
    player.Mesh.asset = unselected
    changed()
    assert(player.Mesh.asset == unselected and not player.Mesh.layer and not player.Mesh.mat)
    check(player, false, true, false)
    player.tableList = true
    player.Mesh.asset = selected
    player.parts[3].bHiddenInGame = false
    changed()
    assert(player.Mesh.asset == target and player.Mesh.layer == abp)
    player.Mesh.asset = second
    changed()
    assert(player.Mesh.asset == targetTwo and not player.Mesh.layer and player.Mesh.mat == matTwo)
    check(player, true, true, true)
    player.Mesh.asset, player.Mesh.mat = opposite, other
    changed()
    assert(player.Mesh.asset == opposite and player.Mesh.mat == other)
    check(player, false, false, false)
    player = actor("respawn", true)
    controller = player.controller
    restart()
    assert(player.Mesh.asset == target)
    check(player, true, true, true)
    controller = peer.controller
    writes = EXPECT.writes
    changed(10)
    assert(EXPECT.writes == writes and peer.Mesh.asset == selected)
    check(peer, false, false, false)
    return EXPECT.loops, EXPECT.failures
end

-- Timing cases captured with the 1.1.1 client. No simulated event is sent merely
-- because the clock advances. A completion may follow all bounded retries.
function exerciseEvents(source, original, replacement, materialName)
    selected = engine(original, "SkeletalMesh")
    unselected = engine("/Game/Other.Other", "SkeletalMesh")
    local target = engine(replacement, "SkeletalMesh")
    local material = engine(materialName, "MaterialInstanceConstant")
    local peer = actor("remote",false)
    player = actor("first",true)
    controller = player.controller
    player.initializing = true
    local applied = "/Game/Pal/Blueprint/System/Volume/BP_PickMainMeshVolume.BP_PickMainMeshVolume_C:OnAppliedMakeInfo"
    local function completed(part)
        signals[applied]({get=function() return nil end},{get=function() return part end})
    end
    local reads, scans = 0, 0
    local get, collect = stats.GetPlayerController, player.K2_GetComponentsByClass
    function stats:GetPlayerController(v,n) reads=reads+1 return get(self,v,n) end
    function player:K2_GetComponentsByClass(t) scans=scans+1 return collect(self,t) end
    assert(load(source))()
    advance(1)
    assert(not signals[applied] and #jobs==1)
    engine(applied,"Function")
    advance(60000)
    assert(#jobs==0 and EXPECT.writes==0, "never map the temporary spawn mesh")
    assert(signals[applied], "bind after the class appears")
    local before = reads
    advance(60000)
    assert(reads==before, "gave up on unfinished spawn")
    player.initializing=false
    notify("/Script/Pal.PalPlayerCharacter:OnCompleteInitializeParameter",peer)
    notify("/Script/Pal.PalPlayerInventoryData:OnUpdateEquipmentSlot",peer.controller.inventory)
    completed(peer.Mesh)
    assert(#jobs==0,"foreign events must not start local updates")
    notify("/Script/Pal.PalPlayerCharacter:OnCompleteInitializeParameter",player)
    for _=1,12 do completed(player.Mesh) end
    assert(#jobs==1,"coalesce native and BP notifications")
    advance(1)
    assert(player.Mesh.asset==target and player.Mesh.mat==material and scans==1)
    assert(#jobs==0)
    before=reads
    advance(60000)
    assert(reads==before and scans==1 and EXPECT.swaps==1,"no idle work")
    -- In one frame, the old avatar is still resident and the game has
    -- temporarily changed its material. Do not write during the transition.
    player.Mesh.mat,player.Mesh.loading=nil,true
    notify("/Script/Pal.PalPlayerInventoryData:OnUpdateEquipmentSlot",controller.inventory)
    advance(120)
    assert(player.Mesh.mat==nil and scans==1 and #jobs==1)
    player.Mesh.asset=unselected
    completed(player.Mesh)
    advance(1)
    player.Mesh.loading=false
    advance(20000)
    assert(player.Mesh.asset==unselected and player.Mesh.mat==nil and scans==2 and #jobs==0)
    -- No mesh callback: the slot event and a finite retry still suffice.
    player.Mesh.loading=true
    notify("/Script/Pal.PalPlayerInventoryData:OnUpdateEquipmentSlot",controller.inventory)
    advance(150)
    player.Mesh.asset,player.Mesh.loading=selected,false
    advance(200)
    assert(player.Mesh.asset==target and EXPECT.swaps==2 and #jobs==0)
    -- Supersede a long load by leaving the world. No stale job can apply
    -- the old avatar to a new pawn before its own event.
    player.Mesh.loading=true
    completed(player.Mesh)
    advance(5)
    assert(#jobs==1)
    signals.preMap()
    player=actor("next",true)
    controller=player.controller
    before=reads
    advance(60000)
    assert(reads==before and player.Mesh.asset==selected)
    controller.pawn=nil
    signals.postMap()
    advance(10)
    assert(#jobs==0,"title screen does not poll for a pawn")
    notify("/Script/Engine.PlayerController:ClientRestart",controller)
    advance(40)
    assert(#jobs==1,"possession may arrive before the pawn")
    controller.pawn=player
    advance(100)
    assert(player.Mesh.asset==target and EXPECT.swaps==3 and #jobs==0)
    assert(peer.Mesh.asset==selected and EXPECT.failures==0)
end

-- Deliberately mix a legacy self-only profile with an opt-in profile.
function exerciseAudience(source, a, b, headPath)
    local pak = a.mesh == a.original
    head = engine(headPath,"SkeletalMesh")
    selected,second = engine(a.original,"SkeletalMesh"),engine(b.original,"SkeletalMesh")
    local target,ownOnly = pak and selected or engine(a.mesh,"SkeletalMesh"),engine(b.mesh,"SkeletalMesh")
    local material = engine(a.mat,"MaterialInstanceConstant")
    engine(b.mat,"MaterialInstanceConstant")
    local layer = engine(a.layer,"AnimBlueprintGeneratedClass")
    engine("/Script/Pal.PalPlayerState","Class")
    local pack = "/Script/Pal.PalGliderObject"
    engine(pack,"Class")
    local gearPath = "/Game/Pal/Model/Character/Player/JetPack/JetPack001/SK_Player_Jetpack001.SK_Player_Jetpack001"
    local gearAsset = engine(gearPath,"SkeletalMesh")
    local function participant(name,isLocal)
        local p = actor(name,isLocal)
        local ps = object("ps-"..name,"/Script/Pal.PalPlayerState")
        p.PlayerState,p.controller.PlayerState = ps,ps
        function ps:GetPawn() return p end
        local item = object(name..".pack",pack)
        local root = engine(name..".mount","SceneComponent")
        local model = mesh(item,"wing",gearAsset)
        function item:K2_GetRootComponent() return root end
        function item:GetAttachParentActor() return p end
        function item:GetComponentByClass() return model end
        function root:GetOwner() return item end
        function root:GetAttachParent() return p.Mesh end
        function root:GetAttachSocketName() return {ToString=function() return "spine_03" end} end
        function model:GetAttachParent() return root end
        function model:K2_GetComponentToWorld() return self end
        model.RelativeScale3D = {X=1,Y=1,Z=1}
        function model:SetRelativeScale3D(v) written(p.Mesh) self.RelativeScale3D=v end
        function p.Mesh:GetNumChildrenComponents() return 1 end
        function p.Mesh:GetChildComponent() return root end
        p.pack = model
        return p
    end
    player = participant("self",true)
    controller = player.controller
    local remote = participant("remote",false)
    local newcomer = participant("later",false)
    if pak then
        -- Only the engine installs these assets. A dynamic material inherits
        -- MI_Body on the field, while some components use the MI directly.
        engine("/Script/Engine.MaterialInstanceDynamic","Class")
        local dynamic = engine("/Transient.Field","MaterialInstanceDynamic")
        dynamic.Parent = material
        remote.Mesh.mat,newcomer.Mesh.mat = dynamic,material
        missing[a.original],missing[a.mat] = true,true
    end
    local foreign = participant("other world",false)
    foreign.world = engine("other","World")
    local ghost = participant("display",false)
    ghost.PlayerState = player.PlayerState
    local roster = {player.PlayerState,remote.PlayerState,foreign.PlayerState,ghost.controller.PlayerState}
    local lookups = 0
    function stats:GetNumPlayerStates(v)
        assert(v == view)
        lookups = lookups+1
        return #roster
    end
    function stats:GetPlayerState(v,i)
        assert(v == view and i>=0 and i<#roster)
        return roster[i+1]
    end
    local applied = "/Game/Pal/Blueprint/System/Volume/BP_PickMainMeshVolume.BP_PickMainMeshVolume_C:OnAppliedMakeInfo"
    engine(applied,"Function")
    local function changedMesh(p)
        signals[applied]( {get=function() return p end}, {get=function() return p.Mesh end} )
    end
    EXPECT.allowed = {[remote]=true,[newcomer]=true}
    player.Mesh.asset = second
    assert(load(source))()
    advance(50)
    assert(player.Mesh.asset==ownOnly and player.pack.RelativeScale3D.X==0.5)
    assert(remote.Mesh.asset==target and remote.Mesh.layer==layer)
    assert((pak and remote.Mesh.mat.Parent or remote.Mesh.mat)==material)
    assert(remote.pack.RelativeScale3D.X==0.8)
    check(remote,true,false,false)
    assert(foreign.Mesh.asset==selected and ghost.Mesh.asset==selected)
    local count = lookups
    advance(30000)
    assert(#jobs==0 and lookups==count,"roster polling")
    -- Remote player changes into a self-only outfit, local changes into shared.
    remote.Mesh.asset,player.Mesh.asset=second,selected
    if pak then remote.Mesh.mat,player.Mesh.mat=nil,material end
    for i=1,3 do changedMesh(remote) changedMesh(player) end
    -- A PAK is visible as soon as the body event fires, before any timers.
    if pak then check(remote,false,false,false) check(player,true,false,false) end
    advance(20)
    assert(remote.Mesh.asset==second and not remote.Mesh.mat and not remote.Mesh.layer)
    check(remote,false,false,false)
    assert(remote.pack.RelativeScale3D.X==1 and player.pack.RelativeScale3D.X==0.8)
    assert(player.Mesh.asset==target and player.Mesh.mat==material)
    -- Late replication, no foreign controller, reordered roster and two peers.
    newcomer.controller=nil
    notify("/Script/Engine.Pawn:OnRep_PlayerState",newcomer)
    advance(30)
    assert(newcomer.Mesh.asset==selected)
    if pak then changedMesh(newcomer) check(newcomer,false,false,false) end
    table.insert(roster,1,newcomer.PlayerState)
    if pak then changedMesh(newcomer) check(newcomer,true,false,false) end
    advance(300)
    assert(newcomer.Mesh.asset==target)
    check(newcomer,true,false,false)
    remote.Mesh.asset=selected
    if pak then
        -- Same original path with a vanilla/competing material must stay visible.
        remote.Mesh.mat=engine("/Game/Pal/Other.Other","MaterialInstanceConstant")
        changedMesh(remote)
        check(remote,false,false,false)
        advance(10)
        check(remote,false,false,false)
        assert(remote.pack.RelativeScale3D.X==1 and not remote.Mesh.layer)
        remote.Mesh.mat,remote.Mesh.loading=material,true
        remote.initializing=true
        changedMesh(remote)
        check(remote,false,false,false)
        remote.initializing=false
        changedMesh(remote)
        check(remote,true,false,false)
        advance(2)
        check(remote,true,false,false)
        assert(not remote.Mesh.layer and #jobs==1)
        remote.Mesh.loading=false
        advance(25)
    end
    changedMesh(remote)
    advance(10)
    assert(remote.Mesh.asset==target and remote.pack.RelativeScale3D.X==0.8)
    if pak then
        assert(EXPECT.swaps==1,"only the private outfit may swap a mesh")
        remote.Mesh.mat,remote.Mesh.loading,remote.Mesh.asset=nil,true,second
        changedMesh(remote)
        check(remote,false,false,false)
        advance(2)
        check(remote,false,false,false)
        remote.Mesh.loading=false
        advance(25)
        assert(remote.pack.RelativeScale3D.X==1 and not remote.Mesh.layer)
    end
    -- The same player can also lose a pawn between notification and apply.
    remote.Mesh.asset=selected
    changedMesh(remote)
    table.remove(roster,3)
    advance(50)
    assert(remote.Mesh.asset==selected)
    newcomer.Mesh.asset=second
    changedMesh(newcomer)
    advance(30)
    assert(newcomer.Mesh.asset==second and newcomer.pack.RelativeScale3D.X==1)
    assert(player.Mesh.asset==target and player.pack.RelativeScale3D.X==0.8)
    newcomer.Mesh.asset=selected
    changedMesh(newcomer)
    signals.preMap()
    advance(30000)
    assert(newcomer.Mesh.asset==selected and #jobs==0)
    return EXPECT.failures
end
