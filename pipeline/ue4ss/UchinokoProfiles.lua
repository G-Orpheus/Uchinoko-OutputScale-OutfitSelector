-- Read only plain data from matching PAK/profile pairs at startup.
-- No cross-mod Lua execution, filesystem writes or polling.
local fitScale, adjustGliders, adjustWeapons, adjustSeats = 1, false, false, false
do
    local function report(s) print("[UchinokoLocal] "..s.."\n") end
    local function readProfile(file, id)
        local path = file.__absolute_path
        if type(path) ~= "string" or path:match("[^/\\]+$") ~= file.__name then return end
        local f = io.open(path,"rb")
        if not f then return end
        local raw = f:read(16385)
        f:close()
        if not raw or #raw > 16384 then return end
        local lines = {}
        for line in raw:gmatch("[^\r\n]+") do lines[#lines+1] = line end
        -- v2 shared private meshes via Lua. v3 mounts the outfit itself.
        local pak = lines[1] == "UchinokoAvatar/3"
        local others = pak or lines[1] == "UchinokoAvatar/2"
        if pak and (#lines < 10 or lines[9] ~= "mesh=outfit") then return end
        if others then
            if #lines < 9 or lines[8] ~= "others=1" then return end
        elseif #lines < 8 or lines[1] ~= "UchinokoAvatar/1" then return end
        if lines[2] ~= "id="..id then return end
        local scale = tonumber(lines[3]:match("^scale=(%d+%.?%d*)$") or "")
        if not scale or scale < 0.01 or scale > 100 then return end
        local fit = {id=id,scale=scale,others=others}
        for i,key in ipairs({"gliders","weapons","seats","hairCalm"}) do
            local value = lines[3+i]:match("^"..key.."=([01])$")
            if not value then return end
            fit[key] = value=="1"
        end
        if scale == 1 and (fit.gliders or fit.weapons or fit.seats) then return end

        local root = "/Game/Pal/Model/Character/Uchinoko/"
        local localRoot = root.."Local/"..id.."/"
        local routes = {}
        for i=(pak and 10 or others and 9 or 8),#lines do
            local key,mode = lines[i]:match("^outfit=(SK_Player_[%w_]+) (%a+)$")
            local entry = catalog[key]
            if not entry or routes[entry.original] then return end
            local layer
            if mode ~= "none" then
                if mode ~= "default" and mode ~= "split" then return end
                local name = entry[mode]
                if not name then return end
                layer = localRoot.."Layers/"..name.."."..name.."_C"
            end
            local mesh = "SK_Uchi_"..key:sub(4)
            routes[entry.original] = {
                others=others, pak=pak, fit=fit, layer=layer,
                mesh=pak and entry.original or localRoot.."Meshes/"..mesh.."."..mesh,
                material=root..id.."/Materials/MI_Body.MI_Body"
            }
        end
        return routes, fit, pak
    end

    local function discover()
        local dirs = IterateGameDirectories()
        local paks = dirs and dirs.Game and dirs.Game.Content and dirs.Game.Content.Paks
        local listing = paks and paks.__files
        if type(listing) ~= "table" then error("Cannot list Content/Paks") end
        local files, configs, owners = {}, {}, {}
        for _,file in pairs(listing) do
            local name = file.__name
            if type(name) == "string" then
                files[name] = true
                local id = name:match("^%[UE4SS%]Uchi_([a-z0-9_]+)_LocalOnly%.uchinoko$")
                if id and #id <= 45 then
                    configs[id] = file
                elseif name == "Uchinoko_LocalOnly_P.pak" or name:match("_PlayerSwap_P%.pak$")
                    or (name:match("^%[UE4SS%].*_LocalOnly_P%.pak$") and not name:match("^%[UE4SS%]Uchi_")) then
                    report("Disable old or global Uchinoko package first: "..name)
                    return
                end
            end
        end
        local ids = {}
        for id in pairs(configs) do ids[#ids+1]=id end
        table.sort(ids)
        for _,id in ipairs(ids) do
            local stem = "[UE4SS]Uchi_"..id.."_LocalOnly"
            local regular,numbered = files[stem.."_P.pak"],files[stem.."_1_P.pak"]
            if regular and numbered then
                report("Duplicate avatar packages: replace the old MOD instead of merging: "..id)
            end
            if regular or numbered then
                local ok,routes,fit,pak = pcall(readProfile,configs[id],id)
                -- Existing v3 exports used the regular name. A numbered
                -- package must never turn a private profile into a shared one.
                if ok and routes and (not numbered or pak) then
                    report("Avatar "..id.." scale "..fit.scale.." gliders="..tostring(fit.gliders)
                        .." weapons="..tostring(fit.weapons).." seats="..tostring(fit.seats)
                        .." hairCalm="..tostring(fit.hairCalm).." others="..tostring(fit.others))
                    for original,route in pairs(routes) do
                        if owners[original] then
                            -- Keep a tombstone even for three or more conflicting profiles.
                            outfits[original] = nil
                            report("Outfit conflict, using original: "..original.." ("..owners[original]..", "..id..")")
                        else
                            owners[original],outfits[original] = id,route
                        end
                    end
                else
                    report("Invalid or unreadable avatar profile: "..id)
                end
            else
                report("Missing avatar PAK: "..id)
            end
        end
    end
    local ok,reason = pcall(discover)
    if not ok then report("Avatar scan failed: "..tostring(reason)) return end
    if not next(outfits) then report("No active outfits. Check avatar PAK and .uchinoko files.") return end
    for _,route in pairs(outfits) do
        adjustGliders = adjustGliders or route.fit.gliders
        adjustWeapons = adjustWeapons or route.fit.weapons
        adjustSeats = adjustSeats or route.fit.seats
    end
end
