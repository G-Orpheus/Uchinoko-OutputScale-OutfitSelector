-- Loaded in the same Lua scope as local_avatar_mock.lua.
function exerciseJoin(source, original, mat, layer, headPath)
    selected = engine(original,"SkeletalMesh")
    head = engine(headPath,"SkeletalMesh")
    local material = engine(mat,"MaterialInstanceConstant")
    local physics = engine(layer,"AnimBlueprintGeneratedClass")
    local applied = "/Game/Pal/Blueprint/System/Volume/BP_PickMainMeshVolume.BP_PickMainMeshVolume_C:OnAppliedMakeInfo"
    local replicated = "/Script/Engine.Pawn:OnRep_PlayerState"
    engine(applied,"Function")
    engine("/Script/Pal.PalPlayerState","Class")
    engine("/Script/Engine.Pawn","Class")
    local roster, actors = {}, {}
    local owners, states, classes, seats = 0,0,0,0
    local find = StaticFindObject
    function StaticFindObject(path)
        if path == "/Script/Pal.PalPlayerCharacter" then classes=classes+1 end
        if path:find("AM_NPC_Female_Sit",1,true) then seats=seats+1 end
        return find(path)
    end
    function stats:GetPlayerController() owners=owners+1 return controller end
    function stats:GetNumPlayerStates() return #roster end
    function stats:GetPlayerState(_,i) states=states+1 return roster[i+1] end
    EXPECT.allowed = {}
    for i=1,32 do
        local p = actor("join"..i,i==1)
        local ps = object("ps"..i,"/Script/Pal.PalPlayerState")
        p.PlayerState,p.controller.PlayerState,p.Mesh.mat = ps,ps,material
        function ps:GetPawn() if self.loaded then return p end end
        function p.Mesh:GetNumChildrenComponents() return 0 end
        function p.Mesh:GetCurrentActiveMontage() return nil end
        ps.loaded = i==1
        actors[i],roster[i] = p,ps
        if i>1 then EXPECT.allowed[p]=true end
    end
    player,controller = actors[1],actors[1].controller
    local function completed(part)
        signals[applied]({get=function() end},{get=function() return part end})
    end
    assert(load(source))()
    advance(50)
    assert(player.Mesh.layer==physics and states==32)
    local reads,checks = owners,classes
    local other = engine("npc","Pawn")
    local unrelated = mesh(other,"part",selected)
    for _=1,400 do completed(unrelated) notify(replicated,other) end
    assert(owners==reads and states==32 and #jobs==0,"unrelated events inspected the player")
    assert(classes-checks<=1,"repeat class searches for the same unrelated pawn type")

    -- The roster was populated before nearby pawns. Resolve only the new
    -- player on each completion, even if several arrive in the same tick.
    for i=2,32 do
        roster[i].loaded=true
        notify(replicated,actors[i])
        completed(actors[i].Mesh)
        check(actors[i],true,false,false)
    end
    assert(states<=64,"synchronous body events walked the entire roster")
    advance(1)
    local first = 0
    for i=2,32 do if actors[i].Mesh.layer==physics then first=first+1 end end
    assert(first>0 and first<=4,"peer physics work must be spread across jobs")
    -- A departing player must not be touched by an already queued job.
    EXPECT.allowed[actors[32]]=nil
    roster[32]=nil
    advance(600)
    assert(actors[32].Mesh.layer==nil)
    for i=2,31 do assert(actors[i].Mesh.layer==physics) end
    assert(seats==0,"standing players must not search for a chair asset")
    assert(#jobs==0 and EXPECT.failures==0)
    local idle=owners+states
    advance(60000)
    assert(owners+states==idle,"the join queue must stop when empty")
    -- Unloading a world discards every pending peer, including a replacement
    -- at a reused roster index.
    roster[32]=actors[32].PlayerState
    EXPECT.allowed[actors[32]]=true
    completed(actors[32].Mesh)
    signals.preMap()
    advance(60000)
    assert(actors[32].Mesh.layer==nil and #jobs==0)
    -- A new world may already have the bodies by the time possession fires.
    -- Show a vanilla peer's original parts and hide every confirmed PAK head
    -- before the first queued physics job.
    for i=2,32 do
        actors[i].Mesh.layer=nil
        actors[i].parts[2].bHiddenInGame=false
    end
    actors[2].Mesh.mat=engine("/Game/Different.Different","MaterialInstanceConstant")
    signals.postMap()
    advance(2)
    check(actors[2],false,false,false)
    for i=3,32 do
        check(actors[i],true,false,false)
        assert(actors[i].Mesh.layer==nil)
    end
    advance(600)
    assert(actors[2].Mesh.layer==nil and actors[32].Mesh.layer==physics and #jobs==0)
end
