local OUTF = io.open(OUT .. "motor.txt", "w")
local bad, good = 0, 0
local function check(name, ok, extra) if ok then good = good + 1 else bad = bad + 1 end OUTF:write(ok and "ok    " or "FALLA ", name, extra and ("  " .. tostring(extra)) or "", "\n") OUTF:flush() end
local function read(f) local h = assert(io.open(f, "rb")) local s = h:read("*a") h:close() return s end
local function near(a, b) if a == b then return true end a, b = a or 0, b or 0 return math.abs(a - b) <= 1e-6 * math.max(1, math.abs(a), math.abs(b)) end
local ok, e = xpcall(function()
	dofile(APP .. "/codigo/puente.lua")
	local json = require "dkjson"
	local function call(a, p) local r = json.decode(OV_call(a, p)) return r.data, r.error, r.trace end
	local a, b = read(APP .. "/ejemplos/actual.xml"), read(APP .. "/ejemplos/meta.xml")
	local function ref(n) local t = {} for l in io.lines(OUT .. n .. ".ref") do local k, v = l:match("^(.-)\t(.+)$") t[k] = tonumber(v) end return t end
	local function same(name, snap, side, r)
		local n, diff, by = 0, {}, {}
		for _, x in ipairs(snap.all) do by[x.k] = x[side] end
		for k, v in pairs(r) do n = n + 1 if v == v and math.abs(v) < 1e14 and not near(by[k], v) then diff[#diff + 1] = k .. "=" .. tostring(by[k]) .. "/" .. v end end
		check(name .. " (" .. n .. " valores)", #diff == 0 and n > 300, table.concat(diff, ", "):sub(1, 600))
	end
	if REF then
		local s, err = call("goal", b) check("carga la meta", s, err); same("meta igual que PoB original", s, "goal", ref("meta"))
		call("config", "0"); s, err = call("currentXml", a) check("carga el actual", s, err); same("actual igual que PoB original", s, "cur", ref("actual"))
		call("config", "1"); s = call("config", "0"); same("apagar la config de la meta restaura todo", s, "cur", ref("actual"))
		s = call("goal", a); local d = 0 for _, x in ipairs(s.stats) do if not near(x.cur, x.goal) then d = d + 1 end end check("misma build en los dos lados, diferencia cero", d == 0, d)
		s = call("clearGoal"); check("quitar la meta", s and not s.hasGoal and s.hasCur); s = call("clearCurrent"); check("quitar el actual", s and not s.hasCur)
	else
		local s = call("goal", b); s = call("currentXml", a)
		-- ítem: la prueba debe dar lo mismo que ponérselo de verdad
		local it, err = call("item", read(APP .. "/ejemplos/item.txt")) check("evalúa el ítem", it, err)
		local function equip(slot) local item = new("Item"):Item((read(APP .. "/ejemplos/item.txt"):gsub("\r", ""))) item:NormaliseQuality() item:BuildModList() build.itemsTab:AddItem(item, true) build.itemsTab.slots[slot]:SetSelItemId(item.id) build.itemsTab:PopulateSlots() build.buildFlag = true runCallback("OnFrame") end
		equip("Ring 1"); local wrong = {} for _, r in ipairs(it.slots[1].rows) do local sd = build.displayStats[tonumber(r.id)] local v = build.calcsTab.mainOutput[sd.stat] if not near(math.floor(r.goal), math.floor(v * ((sd.pc or sd.mod) and 100 or 1) - (sd.mod and 100 or 0) + 1e-7)) then wrong[#wrong + 1] = r.stat .. " " .. r.goal .. "/" .. v end end
		check("ítem probado = ítem puesto (" .. #it.slots[1].rows .. " números)", #wrong == 0 and #it.slots[1].rows > 5, table.concat(wrong, ", "))
		s = call("currentXml", a)
		for _, bad in ipairs({ "", "hola", "Rarity: Rare\nNada\nCosa inventada", "Rareza: Raro\nx", "Item Class: Bows\nRarity: Normal\nCrude Bow" }) do local r, e2 = call("item", bad) check("ítem inválido avisa: " .. bad:sub(1, 12):gsub("\n", " "), (r == nil and e2 and not e2:find("%.lua")) or (r and #r.slots > 0), e2) end
		for _, bad in ipairs({ "", "<x/>", "<PathOfBuilding2>", "{" }) do local r, e2 = call("goal", bad) check("meta inválida avisa", r == nil and e2 and e2 ~= "", e2) end
		s = call("snapshot") check("una meta inválida no rompe lo cargado", s and s.hasGoal and s.hasCur)
		for _, x in ipairs(s.stats) do local r, e2, t = call("detail", x.id) if not r then check("desglose " .. x.stat, false, t) end end check("todos los desgloses abren (" .. #s.stats .. ")", true)
		for _, n in ipairs(s.skills) do local r, e2, t = call("skill", n) check("habilidad " .. n, r and r.skill == n, t) end
		local u, e3, t3 = call("upgrades") check("mejoras", u and #u.list > 10, t3)
		-- personaje con la forma que documenta GGG, armado desde la build de ejemplo
		s = call("clearGoal"); s = call("currentXml", a)
		local inv = { ["Weapon 1"] = "Weapon", ["Weapon 2"] = "Offhand", Helmet = "Helm", ["Body Armour"] = "BodyArmour", Gloves = "Gloves", Boots = "Boots", Amulet = "Amulet", ["Ring 1"] = "Ring", ["Ring 2"] = "Ring2", Belt = "Belt" }
		local char = { id = "x", name = "Prueba", realm = "poe2", class = build.spec.curAscendClassName, league = "Standard", level = 62, equipment = {}, jewels = {}, skills = {}, passives = { hashes = {}, specialisations = { set1 = {}, set2 = {} }, skill_overrides = {}, alternate_ascendancy = 0 } }
		for slot, id in pairs(inv) do local i = build.itemsTab.items[build.itemsTab.slots[slot].selItemId] if i then local function L(t) local r = {} for _, m in ipairs(t) do r[#r + 1] = m.line end return r end char.equipment[#char.equipment + 1] = { id = id, frameType = 2, name = i.title, typeLine = i.baseName, inventoryId = id, ilvl = 60, identified = true, properties = {}, implicitMods = L(i.implicitModLines), explicitMods = L(i.explicitModLines) } end end
		for id, n in pairs(build.spec.allocNodes) do if n.type ~= "ClassStart" and n.type ~= "AscendClassStart" then char.passives.hashes[#char.passives.hashes + 1] = id end end
		for id, n in pairs(build.spec.hashOverrides) do if build.spec.allocNodes[id] then char.passives.skill_overrides[tostring(id)] = { name = n.dn } end end
		for _, g in ipairs({ { "Ice Strike", 12 }, { "Tempest Bell", 10 } }) do char.skills[#char.skills + 1] = { support = false, typeLine = g[1], properties = { { name = "Level", values = { { tostring(g[2]), 0 } } }, { name = "Quality", values = { { "+0%", 0 } } } }, socketedItems = {} } end
		local text = json.encode({ character = char }) local f = io.open(APP .. "/pruebas/personaje.json", "wb") f:write(text) f:close()
		local want = {} for _, x in ipairs(s.all) do want[x.k] = x.cur end
		local c, e4, t4 = call("currentChar", text) check("PoB estima la penalización y se informa", c and c.penalty and not c.penaltyFixed, c and c.penalty) call("penalty", "-60") c, e4, t4 = call("currentChar", text) check("importa personaje de GGG", c, t4)
		if c then local got, off = {}, {} for _, x in ipairs(c.all) do got[x.k] = x.cur end for _, k in ipairs({ "Life", "Mana", "EnergyShield", "FireResist", "ColdResist", "LightningResist", "ChaosResist", "Str", "Dex", "Int", "TotalDPS", "TotalEHP", "Evasion" }) do if not near(got[k], want[k]) then off[#off + 1] = k .. "=" .. tostring(got[k]) .. "/" .. tostring(want[k]) end end check("personaje importado = misma build (13 números)", #off == 0, table.concat(off, ", ")) check("pasivas importadas", c.tree.cur == s.tree.cur, c.tree.cur .. "/" .. s.tree.cur) end
		c = call("currentChar", text); check("importar dos veces no duplica", c and #c.gear == #s.gear and #c.gems == #s.gems)
		for _, bad in ipairs({ "", "{}", '{"error":{"code":1}}', '{"character":{"name":"x"}}' }) do local r, e2 = call("currentChar", bad) check("respuesta rara de GGG avisa", r == nil and e2 and not e2:find("attempt"), e2) end
	end
end, debug.traceback)
if not ok then check("sin errores internos", false, e) end
OUTF:write("TOTAL ", good, " bien, ", bad, " mal\n") OUTF:close()
