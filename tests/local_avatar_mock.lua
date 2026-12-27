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
function LoopInGameThreadWithDelay(ms, fn)
    if ms == 25 then EXPECT.seat = fn return end
    assert(ms == 200)
    EXPECT.tick = fn
end
local world, view = engine("world", "World"), engine("view", "Viewport")
function view:GetWorld() return world end
local selected, second, unselected, opposite = nil, nil, nil, nil
local head, hair, gear, other
local player, controller
local function written(o)
    if not controller.isLocal or not player.isLocal or (o.owner ~= player and o.owner ~= EXPECT.preview) then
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
    for _ = 1, n or 1 do
        assert(EXPECT.tick() == false)
        if EXPECT.seat then
            for i=1,8 do assert(EXPECT.seat() == false) end
        end
        EXPECT.loops = EXPECT.loops + 1
        assert(EXPECT.failures == 0)
    end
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
    tick()
    assert(EXPECT.writes == 0)
    controller = player.controller
    controller.Player.valid = false
    tick()
    controller.Player.valid = true
    controller.pawn = peer
    tick()
    controller.pawn = player
    player.world = peer
    tick()
    player.world = world
    player.Mesh.owner = peer
    tick()
    player.Mesh.owner = player
    player.Mesh.asset = opposite
    tick()
    assert(EXPECT.writes == 0)
    player.Mesh.asset = selected
    missing[privateOne] = true
    tick()
    assert(EXPECT.writes == 0)
    player.Mesh.reject = true
    missing[privateOne] = false
    tick(25)
    check(player, false, false, false)
    assert(player.Mesh.asset == selected)
    player.Mesh.reject = false
    player.parts[3].bHiddenInGame = true -- already hidden by game
    tick(25)
    assert(player.Mesh.asset == target and player.Mesh.mat == mat and player.Mesh.layer == abp)
    check(player, true, true, true)
    local writes = EXPECT.writes
    tick(20)
    assert(EXPECT.writes == writes)
    player.parts[4].bHiddenInGame = false
    player.Mesh.layer = nil
    tick(5)
    assert(player.Mesh.layer == abp)
    check(player, true, true, true)
    player.Mesh.asset = unselected
    tick()
    assert(player.Mesh.asset == unselected and not player.Mesh.layer and not player.Mesh.mat)
    check(player, false, true, false)
    player.tableList = true
    player.Mesh.asset = selected
    player.parts[3].bHiddenInGame = false
    tick()
    assert(player.Mesh.asset == target and player.Mesh.layer == abp)
    player.Mesh.asset = second
    tick()
    assert(player.Mesh.asset == targetTwo and not player.Mesh.layer and player.Mesh.mat == matTwo)
    check(player, true, true, true)
    player.Mesh.asset, player.Mesh.mat = opposite, other
    tick()
    assert(player.Mesh.asset == opposite and player.Mesh.mat == other)
    check(player, false, false, false)
    player = actor("respawn", true)
    controller = player.controller
    tick()
    assert(player.Mesh.asset == target)
    check(player, true, true, true)
    controller = peer.controller
    writes = EXPECT.writes
    tick(10)
    assert(EXPECT.writes == writes and peer.Mesh.asset == selected)
    check(peer, false, false, false)
    return EXPECT.loops, EXPECT.failures
end
