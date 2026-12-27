-- Appended to local_avatar_mock.lua so these tests share its fake local player.
function exerciseFit(source, scale, gliders, seats, original, replacement, mat, layer, weapons, alt)
    selected = engine(original, "SkeletalMesh")
    local avatar = engine(replacement, "SkeletalMesh")
    engine(mat, "MaterialInstanceConstant")
    if layer then engine(layer, "AnimBlueprintGeneratedClass") end
    unselected = engine("/Game/Pal/Other.Other", "SkeletalMesh")
    head = engine("/Game/Head.Head", "SkeletalMesh")
    player = actor("self", true)
    controller = player.controller
    local peer = actor("remote", false)
    local body, children = player.Mesh, {}
    local parent = engine("capsule", "SceneComponent")
    function player:K2_GetRootComponent() return parent end
    function body:GetAttachParent() return parent end
    function body:GetNumChildrenComponents() return #children end
    function body:GetChildComponent(i) return children[i+1] end
    local function v(x,y,z) return {X=x,Y=y,Z=z} end
    local function verify(a,b,note)
        assert(math.abs(a.X-b.X)+math.abs(a.Y-b.Y)+math.abs(a.Z-b.Z)<0.001,
               note.." actual "..a.X..","..a.Y..","..a.Z)
    end
    local class = "/Script/Pal.PalGliderObject"
    engine(class, "Class")
    local wood = "/Game/Pal/Model/Other/GliderWood/SK_GliderWood.SK_GliderWood"
    local wing = "/Game/Pal/Model/Character/Player/JetPack/JetPack001/SK_Player_Jetpack001.SK_Player_Jetpack001"
    local weapon,back = "/Script/Pal.PalWeaponBase","/Script/Pal.PalBackWeaponBase"
    engine(weapon,"Class")
    engine(back,"Class")
    local bowgun = "/Game/Pal/Model/Weapon/Bowgun/SK_Weapon_Bowgun_001/SK_Weapon_Bowgun_001.SK_Weapon_Bowgun_001"
    local sword = "/Game/Pal/Model/Weapon/Melee/SM_Weapon_Melee_003/SK_Weapon_Melee_003.SK_Weapon_Melee_003"
    local function item(path, socket, owner, kind, part)
        local a = object("glider"..(#children+1), kind or class)
        local root = engine(a.name..".Root", "SceneComponent")
        local m = mesh(a, "Visual", engine(path, "SkeletalMesh"))
        function a:K2_GetRootComponent() return root end
        function a:GetAttachParentActor() return owner or player end
        function a:GetComponentByClass(t) assert(m:IsA(t)) return m end
        function root:GetOwner() return a end
        function root:GetAttachParent() return body end
        function root:GetAttachSocketName() return {ToString=function() return socket end} end
        function root:K2_GetComponentToWorld() return root end
        function m:K2_GetComponentToWorld() return m end
        m.RelativeLocation = v(0,0,0)
        function m:K2_SetRelativeLocation(t,sweep,_,teleport)
            assert(not sweep and teleport)
            self.RelativeLocation = t
        end
        function m:GetAttachParent() return root end
        function m:GetFName() return {ToString=function() return part or "Weapon" end} end
        function a:K2_GetComponentsByClass(t)
            assert(m:IsA(t))
            return {{get=function() return m end}}
        end
        m.RelativeScale3D, m.count = v(1,1.2,0.8), 0
        function m:SetRelativeScale3D(value)
            self.RelativeScale3D, self.count = value, self.count + 1
        end
        children[#children+1] = root
        return m
    end
    local hand = item(wood, "Socket_Weapon_L")
    local pack = item(wing, "spine_03")
    local crossbow = item(bowgun,"Socket_Weapon_R",nil,weapon)
    local blade = item(sword,"Socket_Weapon_L",nil,weapon,"SkeletalMesh")
    local holster = item(sword,"Socket_BackWeapon_R",nil,back,"MainMesh")
    local excluded = {
        item(bowgun,"Socket_Weapon_R",peer,weapon),
        item(bowgun,"Socket_Weapon_R",nil,weapon,"Ammo1"),
        item(bowgun,"Socket_BackWeapon_R",nil,weapon),
        item(bowgun,"Socket_Weapon_L",nil,back,"MainMesh"),
        item(wing,"Socket_Weapon_R",nil,weapon),
        item("/Game/Pal/Model/Weapon/PalSphere/SK_Weapon_PalSphere_001.SK_Weapon_PalSphere_001","Socket_Weapon_R",nil,weapon),
        item("/Game/Pal/Model/Character/Monster/P.P","Socket_Weapon_R",nil,weapon),
        item(wood, "Socket_Weapon_R"), item(wing, "Socket_Weapon_L"),
        item("/Game/Pal/Weapon.Weapon", "Socket_Weapon_L"),
        item(wing, "spine_03", peer), item(wood, "Socket_Weapon_L", nil, "Pal")
    }
    local mont = engine("/Game/Pal/Animation/Character/NPC/Female/AM_NPC_Female_Sit.AM_NPC_Female_Sit", "AnimMontage")
    local lib = engine("/Script/Engine.Default__KismetMathLibrary", "Class")
    function parent:K2_GetComponentToWorld() return parent end
    function lib:InverseTransformLocation(t,pt)
        if t==parent then return pt end
        return v(pt.Y,-pt.X,pt.Z+90-172*scale)
    end
    local gap, unfold = 0, 1
    function hand:K2_GetComponentLocation()
        local p = self.RelativeLocation
        return v(-p.Y*unfold,p.X*unfold,p.Z*unfold-90+172*scale+gap)
    end
    function hand:K2_GetComponentScale()
        local r = self.RelativeScale3D
        return v(r.X*unfold,r.Y*unfold,r.Z*unfold)
    end
    local hinge = hand:GetAttachParent()
    function hinge:K2_GetComponentScale() return v(unfold,unfold,unfold) end
    function hand:GetForwardVector() return v(0,1,0) end
    function hand:GetUpVector() return v(0,0,1) end
    function hand:GetRightVector() return v(-1,0,0) end
    function hand:K2_SetWorldLocation(t,sweep,_,teleport)
        assert(not sweep and teleport)
        assert(unfold > 0,"zero scale cannot be inverted")
        self.RelativeLocation = v(t.Y/unfold,-t.X/unfold,(t.Z+90-172*scale-gap)/unfold)
    end
    local hooks = {}
    local glideClass = "/Game/Pal/Blueprint/Component/Glider/BP_GliderComponent.BP_GliderComponent_C"
    engine(glideClass,"Class")
    for _,name in ipairs({"OnStartGliding","OnChangeGliderVisibility","OnEndGliding"}) do
        engine(glideClass..":"..name,"Function")
    end
    local queued = {}
    local function nextFrame()
        local work = queued
        queued = {}
        for _,fn in ipairs(work) do fn() end
    end
    EngineTickAvailable = true
    function ExecuteInGameThreadAfterFrames(n,fn)
        assert(n == 1)
        queued[#queued+1] = fn
        return #queued
    end
    function ExecuteInGameThreadWithDelay(ms,fn)
        if ms~=16 then return delayed(ms,fn) end
        queued[#queued+1] = fn
        return #queued
    end
    local dir = "/Game/Pal/Blueprint/Action/Palmi/"
    local seatClass = dir.."BP_ActionSitChair_Player.BP_ActionSitChair_Player_C"
    local base = dir.."BP_ActionSit_Player_Base.BP_ActionSit_Player_Base_C:"
    engine(seatClass,"Class")
    for _,name in ipairs({"OnBeginAction","MoveCharacterToSit","OnEndAction"}) do engine(base..name,"Function") end
    function RegisterHook(name,fn)
        if name:sub(1,8)=="/Script/" then return bind(name,fn) end
        assert(not hooks[name])
        hooks[name] = fn
    end
    local poseReads = 0
    function body:Montage_IsActive(m)
        poseReads=poseReads+1
        assert(m==mont)
        return self.montage == m
    end
    local idle = v(0,0,-90)
    body.RelativeLocation, body.count = idle, 0
    local function bones()
        return {root=v(0,0,0),thigh_l=v(-40,-8,52),thigh_r=v(-40,8,52),
                calf_l=v(0,-8,52),calf_r=v(0,8,52)}
    end
    local points = bones()
    function body:GetBoneIndex(name) return points[name] and 0 or -1 end
    function body:GetSocketLocation(name)
        local p,t = points[name],self.RelativeLocation
        return v(t.X+p.X*scale,t.Y+p.Y*scale,t.Z+p.Z*scale)
    end
    function body:K2_SetRelativeLocation(t,sweep,_,teleport)
        assert(not sweep and teleport)
        self.RelativeLocation, self.count = t, self.count+1
    end
    local function checkSize(m,s,msg)
        verify(m.RelativeScale3D,v(s,1.2*s,0.8*s),msg)
    end
    local w = weapons and scale or 1
    local s = gliders and scale or 1
    local seated = seats and v(0,0,-90+44*(1-scale)) or idle
    assert(load(source))()
    body.asset = unselected
    body.montage = mont
    changed(3)
    assert(hand.count==0 and pack.count==0 and body.count==0, "unselected outfit")
    player.isLocal = false
    body.asset = selected
    changed(3)
    assert(hand.count==0 and pack.count==0 and body.count==0, "other player")
    player.isLocal = true
    body.reject = true
    changed(3)
    assert(hand.count==0 and pack.count==0 and body.count==0, "failed swap")
    body.reject = false
    body.montage = "ground"
    changed(30)
    assert(body.asset==avatar)
    checkSize(hand,s,"glider")
    checkSize(pack,s,"wing pack")
    checkSize(crossbow,w,"crossbow")
    checkSize(blade,w,"held sword")
    checkSize(holster,w,"stowed sword")
    assert(body.count==0, "ground sit")
    local reads=poseReads
    tick(300)
    assert(#jobs==0 and poseReads==reads,"standing must never poll the seated pose")
    points.neck_01 = v(0,0,132)
    local start = hooks[glideClass..":OnStartGliding"]
    local visible = hooks[glideClass..":OnChangeGliderVisibility"]
    local stop = hooks[glideClass..":OnEndGliding"]
    if gliders then
        assert(start and visible and stop, "glider component hooks")
        local component = object("comp",glideClass)
        local event = {get=function() return component end}
        local function flag(b) return {get=function() return b end} end
        points.weapon_l,points.weapon_r = v(-17,9,128),v(29,9,80)
        function component:GetOwner() return peer end
        start(event)
        assert(#queued==0)
        verify(hand.RelativeLocation,v(0,0,0),"another player's launch")
        function component:GetOwner() return player end
        function component:IsAlwaysVisibleJetpack() return true end
        pack.RelativeScale3D = v(1,1.2,0.8)
        visible(event,flag(true))
        checkSize(pack,s,"visible wing pack")
        assert(#queued==0, "no deployment tracking on the wing pack")
        function component:IsAlwaysVisibleJetpack() return false end
        local all = children
        children = {}
        start(event)
        assert(#queued==1, "start before attachment")
        children = all
        hand.RelativeScale3D = v(1,1.2,0.8)
        visible(event,flag(true))
        checkSize(hand,scale,"immediate visible scale")
        verify(hand.RelativeLocation,v(-5*scale,-7*scale,-26*scale),"left grip before right hand arrives")
        verify(pack.RelativeLocation,v(0,0,0),"jetpack never follows left hand")
        verify(crossbow.RelativeLocation,v(0,0,0),"weapon never follows left hand")
        points.weapon_l.Z,points.weapon_r.Z = 148,148
        nextFrame()
        assert(#queued == 1,"duplicate start invalidated")
        verify(hand.RelativeLocation,v(-5*scale,-6*scale,-6*scale),"both hands within deployment")
        stop(event)
        points.weapon_r.Z = 80
        nextFrame()
        assert(#queued == 0,"cancel queued frames")
        changed()
        verify(hand.RelativeLocation,v(0,0,0),"restore after launch")
        -- Reproduce the collapsing attachment during deployment. Projection
        -- onto the hand must survive both a tiny scale and a jump back to 1.
        gap = 26
        start(event)
        for _,u in ipairs({0,0.001,0.027,0.05,0.1,0.26,0.5,0.75,1,0.04,1}) do
            unfold = u
            nextFrame()
            if u >= 0.027 then
                local p = hand:K2_GetComponentLocation()
                local k = scale*u
                verify(v(p.X-24*k,p.Y+14*k,p.Z-18*k),body:GetSocketLocation("weapon_l"),"opening handle at "..u)
            end
        end
        unfold = 0.05
        nextFrame()
        visible(event,flag(false))
        verify(hand.RelativeLocation,v(0,0,0),"cancel while compressed")
        nextFrame()
        unfold,gap = 1,250
        start(event)
        verify(hand.RelativeLocation,v(0,0,0),"reject implausible deployment")
        stop(event)
        nextFrame()
        gap = 0
        -- Sweep the reaching hand through the old neck-height switch.
        -- The left palm is already in place, so the handle should barely
        -- move. Check the complete trajectory, not just the two endpoints.
        start(event)
        local last = hand.RelativeLocation
        for z=125,148 do
            points.weapon_r.Z = z
            nextFrame()
            local now = hand.RelativeLocation
            local jump = math.sqrt((now.X-last.X)^2 + (now.Y-last.Y)^2 + (now.Z-last.Z)^2)
            assert(jump < 1.25*scale, "grip jump at "..z.." cm: "..jump/scale)
            if z <= 132 then verify(now,v(-5*scale,-7*scale,-6*scale),"wait for reaching hand") end
            last = now
        end
        verify(last,v(-5*scale,-6*scale,-6*scale),"handoff ends at exact two-palm centre")
        -- A fresh visibility callback and a separate equipment event must agree.
        visible(event,flag(true))
        changed()
        verify(hand.RelativeLocation,last,"restart at full reach")
        stop(event)
        nextFrame()
        points.weapon_r.Z = 80
        changed()
        EngineTickAvailable = false
        children = {}
        start(event)
        children = all
        points.weapon_l.Z = 128
        nextFrame()
        verify(hand.RelativeLocation,v(-5*scale,-7*scale,-26*scale),"late attachment without frame API")
        visible(event,flag(false))
        nextFrame()
        assert(#queued==0)
        changed()
        start(event)
        for _=1,182 do nextFrame() end
        assert(#queued == 0,"no permanent opening loop")
        verify(hand.RelativeLocation,v(0,0,0),"low arm offset expired")
        start(event)
        body.asset = unselected
        nextFrame()
        assert(#queued == 0,"no follow after equipment change")
        body.asset = avatar
        changed()
    else
        assert(not start and not visible and not stop)
    end
    points.weapon_l,points.weapon_r = v(-17,9,148),v(29,9,148)
    changed(10)
    local corrected = gliders and v(-5*scale,-6*scale,-6*scale) or v(0,0,0)
    verify(hand.RelativeLocation,corrected,"grip alignment in rotated parent")
    verify(pack.RelativeLocation,v(0,0,0),"wing pack must not shift")
    verify(crossbow.RelativeLocation,v(0,0,0),"weapon must not shift")
    -- Fixed attachment offset can exceed 32 * avatar scale at 0.5x.
    -- Weapon bones are deliberately off the physical palms.
    points.hand_l,points.hand_r = v(-17,9,142),v(29,9,142)
    points.middle_01_l,points.middle_01_r = v(-17,9,150),v(29,9,150)
    points.weapon_l.Z,points.weapon_r.Z,gap = 180,180,19
    changed(3)
    if gliders then
        verify(hand.RelativeLocation,v(-5*scale,-6*scale,-6*scale-19),"actual palms and fixed gap")
        local pos = hand:K2_GetComponentLocation()
        verify(v(pos.X,pos.Y+14*scale,pos.Z-18*scale),v(6*scale,9*scale,-90+148*scale),"handle world centre")
        -- Finger curl moves the grip forward only. The player's horizontal
        -- heading differs from world X and is independent of the mesh pitch.
        function player:GetActorForwardVector() return v(0,0.8,0.6) end
        points.middle_02_l,points.middle_02_r = v(-16,12,151),v(30,12,151)
        changed(6)
        verify(hand.RelativeLocation,v(-2*scale,-6*scale,-6*scale-19),"finger depth without drift")
        points.middle_02_l.Y,points.middle_02_r.Y = 16,16
        changed(3)
        verify(hand.RelativeLocation,v(-2*scale,-6*scale,-6*scale-19),"forward adjustment capped")
        points.middle_02_l = nil
        changed(3)
        verify(hand.RelativeLocation,v(-5*scale,-6*scale,-6*scale-19),"missing finger keeps palms")
        points.middle_02_l,points.middle_02_r = v(-17,5,151),v(29,5,151)
        changed(3)
        verify(hand.RelativeLocation,v(-5*scale,-6*scale,-6*scale-19),"never pull backwards")
        points.middle_02_l,points.middle_02_r = nil,nil
        verify(pack.RelativeLocation,v(0,0,0),"finger correction must ignore wing pack")
        verify(crossbow.RelativeLocation,v(0,0,0),"finger correction must ignore weapon")
    end
    points.hand_l,points.hand_r,gap = nil,nil,0
    points.weapon_l.Z = 148
    points.weapon_r = v(29,9,81)
    changed()
    verify(hand.RelativeLocation,v(0,0,0),"lowered arm restores offset")
    points.weapon_r = v(29,9,500)
    changed()
    verify(hand.RelativeLocation,v(0,0,0),"implausible span")
    points.weapon_r = v(29,9,148)
    changed()
    body.asset = unselected
    changed()
    verify(hand.RelativeLocation,v(0,0,0),"outfit switch restores grip")
    body.asset,points = selected,bones()
    changed()
    local action = object("chair",seatClass)
    function action:GetActionCharacter() return player end
    local event = {get=function() return action end}
    local begin,enter,leave = hooks[base.."OnBeginAction"],hooks[base.."MoveCharacterToSit"],hooks[base.."OnEndAction"]
    local function beginOnly()
        if seats then begin(event) end
        tick(4)
    end
    missing[mont.name],body.montage = true,mont
    beginOnly()
    missing[mont.name],points.calf_l = false,nil
    beginOnly()
    points.calf_l = v(-40,-8,8)
    beginOnly()
    assert(body.count==0, "invalid seat")
    points = bones()
    -- Sitting off-centre must never translate the character along the bench.
    for key,p in pairs(points) do if key~="root" then p.Y=p.Y+3 end end
    if seats then
        beginOnly()
        verify(body.RelativeLocation,seated,"apply on first valid pose")
        body.montage = nil
        leave(event)
        verify(body.RelativeLocation,idle,"no slide when standing")
        assert(enter and leave,"chair hooks")
        function action:GetActionCharacter() return peer end
        enter(event)
        verify(body.RelativeLocation,idle,"other player chair")
        function action:GetActionCharacter() return player end
        action.class = "ground"
        enter(event)
        verify(body.RelativeLocation,idle,"ground action")
        action.class = seatClass
        enter(event)
        verify(body.RelativeLocation,seated,"before the montage starts")
        leave(event)
        verify(body.RelativeLocation,idle,"cancel before the montage")
        enter(event)
        tick(3)
        verify(body.RelativeLocation,idle,"missed cancellation")
        enter(event)
        advance(25)
        verify(body.RelativeLocation,seated,"no slide during montage start")
        body.montage = mont
    end
    tick(3)
    local moves,scales,checks = body.count,hand.count,poseReads
    tick(100)
    verify(body.RelativeLocation,seated,"sit")
    assert(body.count==moves and hand.count==scales and poseReads==checks and #jobs==0, "seat drift or polling")
    if seats then leave(event) end -- end event before the montage stops
    body.montage = nil
    tick()
    verify(body.RelativeLocation,idle,"stand")
    if seats then
        enter(event)
        body.montage = mont
        leave(event)
        enter(event)
        tick(3)
        verify(body.RelativeLocation,seated,"resit cancels earlier stand")
        body.montage = nil
        leave(event)
        verify(body.RelativeLocation,idle,"immediate stand")
    end
    body.montage = mont
    beginOnly()
    verify(body.RelativeLocation,seated,"sit again")
    if alt then
        local otherBody = engine(alt.original, "SkeletalMesh")
        local otherMesh = engine(alt.replacement, "SkeletalMesh")
        local otherMat = engine(alt.mat, "MaterialInstanceConstant")
        local otherLayer = alt.layer and engine(alt.layer, "AnimBlueprintGeneratedClass")
        local originalScale,all = scale,children
        for turn=1,3 do
            -- Leave the wing and holstered weapon detached during the change.
            children = {all[1],all[3]}
            body.asset,scale = otherBody,alt.scale
            changed(3)
            assert(body.asset==otherMesh and body.mat==otherMat and body.layer==otherLayer)
            children = all
            changed(2)
            checkSize(hand,alt.gliders and scale or 1,"second glider")
            checkSize(pack,alt.gliders and scale or 1,"second wing reattached")
            checkSize(crossbow,alt.weapons and scale or 1,"second weapon")
            checkSize(holster,alt.weapons and scale or 1,"second holster reattached")
            verify(body.RelativeLocation,alt.seats and v(0,0,-90+44*(1-scale)) or idle,"second seat")
            children = {all[2],all[5]}
            body.asset,scale = selected,originalScale
            changed(3)
            children = all
            changed(2)
            assert(body.asset==avatar and body.mat==StaticFindObject(mat))
            checkSize(hand,s,"first glider again")
            checkSize(pack,s,"first wing again")
            checkSize(crossbow,w,"first weapon again")
            checkSize(holster,w,"first back weapon again")
            verify(body.RelativeLocation,seated,"first seat again")
        end
    end
    local saved = children
    children = {saved[1],saved[3]}
    body.asset = unselected
    changed()
    checkSize(hand,1,"outfit switch mid-glide")
    checkSize(crossbow,1,"outfit switch holding weapon")
    verify(body.RelativeLocation,idle,"outfit switch seated")
    children = saved
    changed(3)
    checkSize(pack,1,"reattach to vanilla outfit")
    checkSize(holster,1,"weapon reattached on other outfit")
    body.asset = selected
    changed(3)
    checkSize(hand,s,"re-equip")
    checkSize(pack,s,"re-equip wing")
    children = {}
    body.asset = unselected
    changed()
    body.asset = selected
    changed()
    children = saved
    changed(3)
    checkSize(pack,s,"reactivate without double scaling")
    if weapons then
        local loadout = "/Script/Pal.PalPlayerInventoryData:OnUpdateLoadoutSlot"
        local held = "/Script/Pal.PalJetpackGliderComponent:OnWeaponChanged"
        local component = object("weapon selector","/Script/Pal.PalJetpackGliderComponent")
        function component:GetOwner() return peer end
        notify(held,component)
        notify(loadout,peer.controller.inventory)
        assert(#jobs==0,"foreign equipment events")
        function component:GetOwner() return player end
        crossbow.RelativeScale3D = v(1,1.2,0.8)
        notify(held,component)
        advance(2)
        checkSize(crossbow,w,"weapon drawn")
        children = {}
        holster.RelativeScale3D = v(1,1.2,0.8)
        for _=1,5 do notify(loadout,controller.inventory) end
        assert(#jobs==2,"coalesce loadout notifications")
        advance(75)
        children = saved
        advance(100)
        checkSize(holster,w,"stowed weapon attached after notification")
        assert(#jobs==0)
        children = {}
        body.asset = unselected
        changed()
        children = saved
        notify(held,component)
        advance(2)
        checkSize(holster,1,"reattach when no longer selected")
        body.asset = selected
        changed()
    end
    -- Repeated transient glider spawns must not evict a still-equipped item.
    for _=1,70 do
        local transient = item(wood, "Socket_Weapon_L")
        changed()
        checkSize(transient,s,"new item")
        table.remove(children)
    end
    checkSize(hand,s,"resident glider")
    checkSize(pack,s,"resident wing pack")
    checkSize(crossbow,w,"resident crossbow")
    checkSize(holster,w,"resident stowed sword")
    if not weapons and not (alt and alt.weapons) then assert(crossbow.count+blade.count+holster.count==0) end
    pack.RelativeScale3D = v(7,7,7)
    body.RelativeLocation = v(1,2,3)
    changed(3)
    body.asset = unselected
    changed(3)
    checkSize(hand,1,"restored after repeat")
    checkSize(crossbow,1,"restored weapon")
    verify(pack.RelativeScale3D,v(7,7,7),"other mod size")
    verify(body.RelativeLocation,v(1,2,3),"other mod location")
    for _,m in ipairs(excluded) do assert(m.count==0,"wrong item") end
    assert(not body.RelativeScale3D and not parent.RelativeLocation)
    assert(peer.Mesh.asset == selected and EXPECT.failures==0)
    return EXPECT.loops
end
