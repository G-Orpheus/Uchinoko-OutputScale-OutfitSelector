-- Only retain numbers, strings and copied vectors, never an engine object.
-- A standalone export has one default fit. Shared routes carry their own.
do
    local defaultFit = {scale=fitScale, gliders=adjustGliders, weapons=adjustWeapons, seats=adjustSeats}
    local function fitOf(appearance)
        return appearance and appearance.route.fit or defaultFit
    end
    local function copy(v)
        return {X=v.X, Y=v.Y, Z=v.Z}
    end

    local function close(a,b)
        return math.abs(a.X-b.X)<0.001 and math.abs(a.Y-b.Y)<0.001 and math.abs(a.Z-b.Z)<0.001
    end

    local function times(v,s)
        return {X=v.X*s, Y=v.Y*s, Z=v.Z*s}
    end

    local function plus(a,b)
        return {X=a.X+b.X, Y=a.Y+b.Y, Z=a.Z+b.Z}
    end

    local function delta(a,b)
        return {X=a.X-b.X, Y=a.Y-b.Y, Z=a.Z-b.Z}
    end

    local function length(v)
        return math.sqrt(v.X*v.X + v.Y*v.Y + v.Z*v.Z)
    end

    -- Steam 1.1.1 inventory. A socket alone is NOT evidence of a glider.
    -- The Legendary item inherits the base mesh. Tera uses the Iron mesh.
    local gliders = {
        ["/Game/Pal/Model/Other/GliderWood/SK_GliderWood.SK_GliderWood"] = "socket_weapon_l",
        ["/Game/Pal/Model/Other/GliderBone/SK_GliderBone.SK_GliderBone"] = "socket_weapon_l",
        ["/Game/Pal/Model/Other/GliderIron/SK_GliderIron.SK_GliderIron"] = "socket_weapon_l",
        ["/Game/Pal/Model/Weapon/Glider/SK_Weapon_Glider_001/SK_Weapon_Glider_001.SK_Weapon_Glider_001"] = "socket_weapon_l",
        ["/Game/Pal/Model/Character/Player/JetPack/JetPack001/SK_Player_Jetpack001.SK_Player_Jetpack001"] = "spine_03"
    }

    -- Equipment may be detached while the outfit changes. Match only the
    -- exact item when it reappears. Keep a bounded history for pooled items.
    local function trimDetached(history)
        local sizes,frame = history.sizes,history.frame
        -- Evict only stale entries, never a component that is still attached.
        while history.count > 64 do
            local oldest
            for key,info in pairs(sizes) do
                if info.seen < frame-1 and (not oldest or info.seen < sizes[oldest].seen) then
                    oldest = key
                end
            end
            if not oldest then return end
            sizes[oldest],history.count = nil,history.count-1
        end
    end

    -- Steam 1.1.1 player equipment. The glider and some non-weapon items
    -- also use hand sockets. Require a native weapon, the correct socket,
    -- and exactly one matching main mesh. Never edit projectiles or effects.
    local weaponFamilies = {
        AssaultRifle=true, Handgun=true, Shotgun=true, SubmachineGun=true, SniperRifle=true,
        Bow=true, Bowgun=true, Melee=true, ClubWood=true, ChopperKnife=true, Hammer=true,
        Flamethrower=true, RocketLauncher=true, GrenadeLauncher=true, GrapplingGun=true,
        AncientWeapon=true, Octavia=true, Yakushima=true, PalSphereLancher=true, HarvestTool=true
    }
    local heldParts = {Weapon=true, SkeletalMesh=true, WeaponMesh=true, Mesh=true}
    local function weaponMesh(owner, root, socket)
        local back = socket == "socket_backweapon_l" or socket == "socket_backweapon_r"
        if back then
            if not typed(owner,"/Script/Pal.PalBackWeaponBase") then return end
        elseif (socket ~= "socket_weapon_l" and socket ~= "socket_weapon_r")
            or not typed(owner,"/Script/Pal.PalWeaponBase") then return end

        local found, mesh
        for _,part in pairs(components(owner,nil)) do
            local name = part:GetFName():ToString()
            if ((back and name == "MainMesh") or (not back and heldParts[name]))
                and same(part:GetAttachParent(),root) then
                local path = pathOf(part:GetSkeletalMeshAsset())
                local family = path and path:match("^/Game/Pal/Model/Weapon/([^/]+)/.+%.SK_")
                if weaponFamilies[family] or path == "/Game/Pal/Model/Character/NPC/SK_NPC_Male_Ninja01/SK_NPC_Male_Ninja01Weapon.SK_NPC_Male_Ninja01Weapon" then
                    if found then return end
                    found,mesh = part,path
                end
            end
        end
        return found,mesh
    end

    -- Grip centre in the mesh's local centimetres. Steam 1.1.1 LOD0 handle
    -- centres agree within a centimetre on Wood, Bone, Iron and the base mesh.
    local grip = {X=14,Y=0,Z=-22.5}
    local function palmTargets(pawn,body,scale,opening)
        local function point(name)
            local key = helpers.FindOrAddFName(name)
            if body:GetBoneIndex(key) < 0 then return end
            return copy(body:GetSocketLocation(key))
        end
        local function palm(side)
            local wrist,knuckle = point("hand_"..side),point("middle_01_"..side)
            if wrist and knuckle then
                local finger = delta(knuckle,wrist)
                if length(finger) > scale and length(finger) < 20*scale then
                    local bend = point("middle_02_"..side)
                    if bend then
                        local joint = length(delta(bend,knuckle))
                        if joint < 0.5*scale or joint > 10*scale then bend = nil end
                    end
                    return plus(wrist,times(finger,0.75)),bend
                end
            end
            return point("weapon_"..side)
        end
        local left,leftFinger = palm("l")
        local right,rightFinger = palm("r")
        local neck = point("neck_01")
        if not (left and neck) then return end
        if not right then
            if opening then return left,nil,0 end
            return
        end
        local rise = (math.min(left.Z,right.Z) - neck.Z)/scale
        local span = length(delta(right,left))/scale
        if rise < 0 or span < 18 or span > 90 then
            if opening then return left,nil,0 end
            return
        end
        -- Don't snap to the midpoint as the second hand crosses the neck.
        -- Follow the pose (centimetres at avatar scale), not a frame timer.
        local t = math.min(1,rise/14)
        -- Align depth to the bend of the fingers once both hands come up.
        -- Use the player's horizontal heading: the glider pitches during
        -- deployment, so its local X would also move the grips vertically.
        local hands = times(plus(left,right),0.5)
        if leftFinger and rightFinger then
            local forward = copy(pawn:GetActorForwardVector())
            forward.Z = 0
            local size = length(forward)
            if size > 0.01 then
                forward = times(forward,1/size)
                local bend = times(plus(leftFinger,rightFinger),0.5)
                local d = delta(bend,hands)
                local depth = math.max(0,math.min(3*scale,d.X*forward.X + d.Y*forward.Y))
                hands = plus(hands,times(forward,depth))
            end
        end
        return left,hands,t*t*(3-2*t)
    end

    -- Use the visible mesh's axes in world space, including its inherited
    -- scale. The socket on the left hand is not the centre of the handles.
    local function gripCentre(part)
        local pos = copy(part:K2_GetComponentLocation())
        local scale = copy(part:K2_GetComponentScale())
        local forward = times(copy(part:GetForwardVector()),grip.X*scale.X)
        local up = times(copy(part:GetUpVector()),grip.Z*scale.Z)
        return plus(plus(pos,forward),up),pos,scale
    end

    local function alignGrip(body,part,saved,pawn,opening)
        local left,hands,weight
        if pawn then left,hands,weight = palmTargets(pawn,body,saved.scale,opening) end
        if not left then saved.gripY,saved.reaching = nil,nil end
        if not left and not saved.offset then return end
        local current = copy(part.RelativeLocation)
        if saved.offset and not close(current,saved.offset.after) then
            if not close(current,saved.offset.before) then return end
            saved.offset = nil
        end
        -- A partial deployment may have a very large *local* offset. Drop
        -- it synchronously before solving the next pose, even after a scale
        -- discontinuity. Never restore over a transform another mod wrote.
        if saved.offset and (not left or saved.offset.transient) then
            current = saved.offset.before
            part:K2_SetRelativeLocation(current,false,{},true)
            if not close(part.RelativeLocation,current) then return end
            saved.offset = nil
        end
        if not left then return end
        local parent = copy(part:GetAttachParent():K2_GetComponentScale())
        local smallest = math.min(math.abs(parent.X),math.abs(parent.Y),math.abs(parent.Z))
        -- The opening animation starts fully collapsed. Do not invert a
        -- singular transform, or leave a compressed offset on a pooled item.
        if not (smallest >= 0.02) or (smallest < 0.99 and not opening) then return end
        local centre,pos,scale = gripCentre(part)
        if weight < 1 and (opening or saved.reaching) then
            -- Select one point on the left handle for the whole reach. A
            -- corrected centre fed back into this projection can flip sides.
            local axis = copy(part:GetRightVector())
            if not saved.gripY then
                local d = delta(left,centre)
                local y = axis.X*d.X + axis.Y*d.Y + axis.Z*d.Z
                local width = math.abs(scale.Y)
                if not (width > 0) then return end
                local along = math.max(20,math.min(math.abs(y)/width,30))
                saved.gripY = y>0 and along or -along
            end
            local anchor = delta(left,times(axis,saved.gripY*math.abs(scale.Y)))
            hands = hands and plus(anchor,times(delta(hands,anchor),weight)) or anchor
        end
        saved.reaching = weight < 1 and (opening or saved.reaching)
        local shift = delta(hands,centre)
        local before = saved.offset and saved.offset.before or current
        local distance = length(shift)
        if distance < ((opening or saved.reaching) and 0.03 or 0.6) then return end
        -- The weapon socket can be farther from the palm during the reach.
        -- Keep the narrower guard for normal flight.
        local limit = math.min(60,30+20*saved.scale)
        if opening then limit = limit+20 end
        if not (distance <= limit) then
            logOnce("grip-range-"..saved.scale,string.format("Glider outside range: %.1f cm",distance))
            return
        end
        part:K2_SetWorldLocation(plus(pos,shift),false,{},true)
        local after = copy(part.RelativeLocation)
        local residual = length(delta(hands,gripCentre(part)))
        -- A 36 cm world correction can exceed 13 m locally at 2.7% scale.
        -- Rotation preserves length. Convert each local axis to world cm.
        local d = delta(after,before)
        local displacement = length({X=d.X*parent.X,Y=d.Y*parent.Y,Z=d.Z*parent.Z})
        if not (displacement <= limit and residual < distance) then
            part:K2_SetRelativeLocation(current,false,{},true)
            logOnce("grip-reject-"..saved.scale,"Glider did not converge, restored original position.")
            return
        end
        saved.offset = {before=before,after=after,transient=smallest < 0.99}
        local label = saved.reaching and "Glider opening" or "Glider grip"
        logOnce(label..saved.scale,string.format(
            "%s %.2fx world delta (cm) %.1f %.1f %.1f, residual %.1f",
            label,saved.scale,shift.X,shift.Y,shift.Z,residual))
    end

    local function fitItem(pawn, body, root, fit, inventory, deployment, slot)
        local history = slot.history
        local sizes,frame = history.sizes,history.frame
        if not valid(root) then return end
        local owner = root:GetOwner()
        if not valid(owner) or same(owner,pawn) or not same(owner:K2_GetRootComponent(),root)
            or not same(root:GetAttachParent(),body) or not same(owner:GetAttachParentActor(),pawn) then return end
        local socket = root:GetAttachSocketName():ToString():lower()
        if deployment and socket ~= "socket_weapon_l" then return end
        local component,path,handGlider,wanted
        if adjustGliders and typed(owner,"/Script/Pal.PalGliderObject") then
            component = owner:GetComponentByClass(StaticFindObject("/Script/Engine.SkeletalMeshComponent"))
            if not valid(component) or not same(component:GetOwner(),owner)
                or not same(component:GetAttachParent(),root) then return end
            path = pathOf(component:GetSkeletalMeshAsset())
            if gliders[path] ~= socket then return end
            handGlider = socket == "socket_weapon_l" and not inventory
            wanted = fit and fit.gliders
        elseif not deployment and adjustWeapons then
            component,path = weaponMesh(owner,root,socket)
            wanted = fit and fit.weapons
        end
        if not component then return end

        -- Never resize the actor, player mesh, weapon socket, or a Pal.
        local key = owner:GetFullName().."#"..owner:GetAddress().."/"..component:GetAddress().."/"..path
        local saved = sizes[key]
        if deployment == "cancel" then
            if handGlider and saved then alignGrip(body,component,saved,nil) end
            return
        end
        if not saved and not wanted then return end
        local current = copy(component.RelativeScale3D)
        -- An item can be detached while switching outfits. Restore the original
        -- scale on reattachment before applying the next avatar's settings.
        if saved and (not wanted or saved.scale ~= fit.scale) then
            if handGlider and saved.offset then alignGrip(body,component,saved,nil) end
            if close(current,saved.after) then
                component:SetRelativeScale3D(saved.before)
                current = copy(component.RelativeScale3D)
                if not close(current,saved.before) then return end
            elseif not close(current,saved.before) then
                return
            end
            sizes[key],history.count,saved = nil,history.count-1,nil
            if not wanted then return end
        end
        -- Do not compound a previous adjustment or overwrite a third party.
        if saved then
            saved.seen = frame
            if close(current,saved.after) then
                if handGlider then alignGrip(body,component,saved,pawn,slot.launch ~= nil) end
                return
            end
            if not close(current,saved.before) then return end
        else
            saved = {before=current,after=times(current,fit.scale),scale=fit.scale,seen=frame}
            sizes[key],history.count = saved,history.count+1
        end
        component:SetRelativeScale3D(saved.after)
        if close(component.RelativeScale3D,saved.after) then
            logOnce("fit-"..path.."-"..fit.scale, "Scaled "..path.." by "..fit.scale.." at "..socket)
            if handGlider then alignGrip(body,component,saved,pawn,slot.launch ~= nil) end
        end
    end

    local function empty(slot)
        return not slot.history or slot.history.count == 0
    end
    local function fitEquipment(pawn,body,active,inventory,slot,deployment)
        local fit = active and fitOf(inventory and preview or slot.current)
        if not (fit and (fit.gliders or fit.weapons)) and empty(slot) then return end
        slot.history = slot.history or {sizes={},count=0,frame=0}
        slot.history.frame = slot.history.frame+1
        for i=0,body:GetNumChildrenComponents()-1 do
            local ok,err = pcall(fitItem,pawn,body,body:GetChildComponent(i),fit,inventory,deployment,slot)
            if not ok then logOnce("fit-item","Item skipped: "..tostring(err)) end
        end
        trimDetached(slot.history)
    end

    if adjustWeapons then
        -- A weapon placed on the back does not trigger OnWeaponChanged.
        -- The loadout signal can precede attachment, so settle it once.
        requestEquipment = function(pawn,loadout,slot)
            slot = slot or mine
            local state = slot.current
            if empty(slot) and not (state and fitOf(state).weapons) then return end
            local appearance,id = state,pawn:GetAddress()
            local function apply()
                if slot.current ~= appearance then return end
                local p,b = bodyFor(slot)
                if not p or p:GetAddress() ~= id then return end
                if state and (id ~= state.pawn or b:GetAddress() ~= state.body
                    or pathOf(b:GetSkeletalMeshAsset()) ~= state.route.mesh) then return end
                -- A pooled weapon can reattach after changing back to vanilla.
                fitEquipment(p,b,state ~= nil,false,slot)
            end
            defer("weapon"..slot.key,1,apply)
            if loadout then defer("back"..slot.key,150,apply) end
        end
    end

    if adjustGliders then
        local componentClass = "/Game/Pal/Blueprint/Component/Glider/BP_GliderComponent.BP_GliderComponent_C"
        local function schedule(fn)
            if EngineTickAvailable and type(ExecuteInGameThreadAfterFrames) == "function" then
                return ExecuteInGameThreadAfterFrames(1,fn)
            elseif type(ExecuteInGameThreadWithDelay) == "function" then
                return ExecuteInGameThreadWithDelay(16,fn)
            end
            return false
        end

        -- The component can signal before the item is attached. Reacquire
        -- it on the following frames, only during this local deployment.
        local function openingStep(slot,window)
            local state = slot.current
            if slot.launch ~= window then return end
            if state ~= window.appearance then
                slot.launch = nil
                return
            end
            local pawn,body = bodyFor(slot)
            if not pawn or pawn:GetAddress() ~= state.pawn or body:GetAddress() ~= state.body
                or pathOf(body:GetSkeletalMeshAsset()) ~= state.route.mesh then
                slot.launch = nil
                return
            end
            if window.left <= 0 or (window.untilTime and os.clock() >= window.untilTime) then
                slot.launch = nil
                fitEquipment(pawn,body,true,false,slot)
                return
            end
            window.left = window.left-1
            fitEquipment(pawn,body,true,false,slot,"opening")
            if schedule(function()
                if slot.launch ~= window then return end
                local ok,err = pcall(openingStep,slot,window)
                if not ok then
                    slot.launch = nil
                    logOnce("glider-step","Glider opening skipped: "..tostring(err))
                end
            end) == false then slot.launch = nil end
        end

        local function event(context,name,visible)
            local component = context:get()
            if not typed(component,componentClass) then return end
            local slot = slotFor(component:GetOwner())
            if not slot then return end
            local state = slot.current
            if empty(slot) and not (state and fitOf(state).gliders) then return end
            local pawn,body = bodyFor(slot)
            if not pawn or not same(component:GetOwner(),pawn) then return end
            if state and (pawn:GetAddress() ~= state.pawn or body:GetAddress() ~= state.body
                or pathOf(body:GetSkeletalMeshAsset()) ~= state.route.mesh) then return end
            if not state or not fitOf(state).gliders then
                fitEquipment(pawn,body,state ~= nil,false,slot)
                return
            end
            if name == "OnChangeGliderVisibility" and type(visible) ~= "boolean" then
                visible = visible and visible:get()
            end
            if name == "OnEndGliding" or (name == "OnChangeGliderVisibility" and visible ~= true) then
                slot.launch = nil
                fitEquipment(pawn,body,true,false,slot,"cancel")
                return
            end
            if component.IsAlwaysVisibleJetpack and component:IsAlwaysVisibleJetpack() then
                slot.launch = nil
                fitEquipment(pawn,body,true,false,slot)
                return
            end
            -- Startup and visibility can arrive together. Supersede the
            -- previous window; its queued callback cannot modify the next item.
            slot.launch = {appearance=state, left=180, untilTime=os and os.clock and os.clock()+1.2}
            logOnce("deployment-"..name,"Glider deployment: "..name)
            openingStep(slot,slot.launch)
        end

        local bound = {}
        local function bind(name)
            if bound[name] then return true end
            local path = componentClass..":"..name
            if not valid(StaticFindObject(path)) then return false end
            local ok,err = pcall(RegisterHook,path,function(context,visible)
                local success,reason = pcall(event,context,name,visible)
                if not success then
                    logOnce("glider-event-"..name,"Glider event skipped: "..tostring(reason))
                end
            end)
            if not ok then logOnce(path,"Glider event unavailable: "..tostring(err)) end
            bound[name] = ok
            return ok
        end
        watchGlider = function()
            if type(RegisterHook) ~= "function" then return end
            local start,show,stop = bind("OnStartGliding"),bind("OnChangeGliderVisibility"),bind("OnEndGliding")
            if start and show and stop then watchGlider = nil end
        end
    end

    local chair = "/Game/Pal/Animation/Character/NPC/Female/AM_NPC_Female_Sit.AM_NPC_Female_Sit"

    local function sitting(body)
        local anim = body:GetAnimInstance()
        if not valid(anim) then return false end
        -- Most players stream in standing. Avoid a global asset lookup in
        -- that case. A different active montage doesn't rule out the chair.
        local ok,active = pcall(function() return anim:GetCurrentActiveMontage() end)
        if ok and not valid(active) then return false end
        local montage = StaticFindObject(chair)
        -- Passing null to Montage_IsActive would match ANY montage.
        if not valid(montage) or pathOf(montage) ~= chair then return false end
        return anim:Montage_IsActive(montage)
    end

    local function chairShift(body,parent,scale)
        local lib = StaticFindObject("/Script/Engine.Default__KismetMathLibrary")
        if not valid(lib) then return end
        local transform = parent:K2_GetComponentToWorld()
        local function point(name)
            local bone = helpers.FindOrAddFName(name)
            if body:GetBoneIndex(bone) < 0 then return end
            return copy(lib:InverseTransformLocation(transform,body:GetSocketLocation(bone)))
        end
        local root, left, right = point("root"), point("thigh_l"), point("thigh_r")
        local kneeL, kneeR = point("calf_l"), point("calf_r")
        if not (root and left and right and kneeL and kneeR) then return end
        local legL, legR = delta(kneeL,left), delta(kneeR,right)
        if math.abs(legL.Z) >= 0.6*length(legL) or math.abs(legR.Z) >= 0.6*length(legR) then return end

        -- Estimate the underside of the hips, not the standing pelvis height.
        -- Restore the seat contact relative to the animation root in parent space.
        local contact = delta(times(plus(left,right),0.5),root)
        contact.Z = contact.Z - 0.5*length(delta(left,right))
        local unscaled = times(contact,1/scale)
        -- Keep the game's seat anchor in the horizontal plane. Scaling about
        -- the feet already brings the hips of a smaller avatar forward.
        local shift = {X=0,Y=0,Z=unscaled.Z-contact.Z}
        if not (unscaled.Z > 10 and unscaled.Z < 75 and length(unscaled) < 95
            and length(shift) <= 65) then
            logOnce("seat-range", "Skipped unexpected seated pose or offset.")
            return
        end
        return shift
    end

    local function fitChair(pawn,body,active,entering,slot)
        local state = slot.current
        local saved = state.seat
        if not active and not saved then return end
        local seated = active and (entering or sitting(body))
        if not seated and not saved then return end
        local parent = body:GetAttachParent()
        if not same(parent,pawn:K2_GetRootComponent()) then return end
        local current = copy(body.RelativeLocation)
        if not saved then
            local scale = fitOf(state).scale
            -- 1.1.1 chair contact height observed at 43.5 and 45 cm.
            local shift = entering and {X=0,Y=0,Z=44*(1-scale)} or chairShift(body,parent,scale)
            if not shift or not (math.abs(shift.Z) <= 65) then return end
            saved = {before=current, after=plus(current,shift)}
            state.seat = saved
        elseif not close(current,saved.after) and not close(current,saved.before) then
            if not seated then state.seat = nil end
            return
        end
        local target = seated and saved.after or saved.before
        if not close(current,target) then
            body:K2_SetRelativeLocation(target,false,{},true)
            if not close(body.RelativeLocation,target) then return end
        end
        if not seated then
            state.seat = nil
        else
            logOnce("fit-chair-"..state.route.mesh,string.format("Seat offset (cm) 0 0 %.1f (%s)",
                saved.after.Z-saved.before.Z,entering and "action" or "pose"))
        end
    end

    if adjustSeats then
        local folder = "/Game/Pal/Blueprint/Action/Palmi/"
        local class = folder.."BP_ActionSitChair_Player.BP_ActionSitChair_Player_C"
        local base = folder.."BP_ActionSit_Player_Base.BP_ActionSit_Player_Base_C:"
        local function seatEvent(context,name)
            local action = context:get()
            if not typed(action,class) then return end
            local slot = slotFor(action:GetActionCharacter())
            local state = slot and slot.current
            if not state or not fitOf(state).seats then return end
            local pawn,body = bodyFor(slot)
            if not pawn or pawn:GetAddress() ~= state.pawn or body:GetAddress() ~= state.body
                or not same(action:GetActionCharacter(),pawn)
                or pathOf(body:GetSkeletalMeshAsset()) ~= state.route.mesh then return end
            -- MoveCharacterToSit precedes the first valid pose. The end can
            -- also arrive before the montage has stopped. Recheck just these
            -- transitions, superseding a stale callback if the player resits.
            local appearance = state
            local ending = name == "OnEndAction"
            pending["chair"..slot.key] = nil
            if ending and not state.seat then return end
            if name == "MoveCharacterToSit" then fitChair(pawn,body,true,true,slot)
            elseif ending then
                fitChair(pawn,body,true,false,slot)
                if not state.seat then return end
            end
            local function settle(left)
                if slot.current ~= appearance then return end
                local p,b = bodyFor(slot)
                if not p or p:GetAddress() ~= state.pawn or b:GetAddress() ~= state.body
                    or pathOf(b:GetSkeletalMeshAsset()) ~= state.route.mesh then return end
                fitChair(p,b,not ending or left>0,false,slot)
                if left>0 and ((ending and state.seat) or (not ending and not state.seat)) then
                    defer("chair"..slot.key,100,function() settle(left-1) end)
                end
            end
            defer("chair"..slot.key,ending and 30 or 320,function() settle(3) end)
        end
        local bound = {}
        watchSeat = function()
            local all = true
            for _,name in ipairs({"OnBeginAction","MoveCharacterToSit","OnEndAction"}) do
                if not bound[name] and valid(StaticFindObject(base..name)) then
                    local ok,err = pcall(RegisterHook,base..name,function(context)
                        local success,reason = pcall(seatEvent,context,name)
                        if not success then logOnce("seat-event", "Seat callback skipped: "..tostring(reason)) end
                    end)
                    if ok then bound[name] = true
                    else logOnce("seat-hook-"..name,"Seat event unavailable: "..tostring(err)) end
                end
                if not bound[name] then all = false end
            end
            if all then watchSeat = nil end
        end
    end

    updateFit = function(pawn,body,active,inventory,newAppearance,slot)
        slot = slot or mine
        local state = slot.current
        if not active and not inventory then
            slot.launch = nil
            pending["weapon"..slot.key],pending["back"..slot.key] = nil,nil
        end
        local function safely(key,fn)
            local ok,err = pcall(fn,pawn,body,active,inventory,slot)
            if not ok then logOnce("fit-error-"..key,key.." skipped: "..tostring(err)) end
        end
        if adjustGliders or adjustWeapons then safely("Equipment",fitEquipment) end
        if adjustSeats and state and not inventory and fitOf(state).seats then
            if not active then pending["chair"..slot.key] = nil end
            if newAppearance or not active then safely("Chair",fitChair) end
        end
    end
end
