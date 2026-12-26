-- Joyas del árbol, árbol interactivo, guardar como meta y armas copiadas
local OUTF = io.open(OUT .. "arbol.txt", "w")
local bad, good = 0, 0
local function check(name, ok, extra) if ok then good = good + 1 else bad = bad + 1 end OUTF:write(ok and "ok    " or "FALLA ", name, extra ~= nil and ("  " .. tostring(extra)) or "", "\n") OUTF:flush() end
local function near(a, b) a, b = a or 0, b or 0 return math.abs(a - b) <= 1e-6 * math.max(1, math.abs(a), math.abs(b)) end
local ok, e = xpcall(function()
	dofile(APP .. "/codigo/puente.lua")
	local json = require "dkjson"
	local h = io.open(APP .. "/pruebas/personaje.json", "rb") local text = h:read("*a") h:close()
	local function call(a, p) local r = json.decode(OV_call(a, p)) return r.data, r.error, r.trace end
	local function item(c, id) for i, x in ipairs(c.equipment) do if x.inventoryId == id then return x, i end end end
	local function load(f) local c = json.decode(text) if f then f(c.character) end local s, err, t = call("currentChar", json.encode(c)) if not s then check("carga", false, t or err) error("no cargó") end return s end
	local function res(s, id) for _, r in ipairs(s.resist) do if r.id == id then return r.cur.total end end end
	local function gem(name, level, inner) return { support = false, typeLine = name, properties = { { name = "Level", values = { { tostring(level), 0 } } } }, socketedItems = inner or {} } end
	local function hojas(c, n)
		OV_call("currentChar", require("dkjson").encode({ character = c }))
		local r, list = {}, build.spec.allocNodes
		for id, node in pairs(list) do
			local links = 0 for _, o in ipairs(node.linked or {}) do if list[o.id] then links = links + 1 end end
			if links == 1 and not node.ascendancyName and not node.isQuestReward and #r < n then r[#r + 1] = id end
		end
		for _, id in ipairs(r) do for i = #c.passives.hashes, 1, -1 do if c.passives.hashes[i] == id then table.remove(c.passives.hashes, i) end end end
		return r
	end
	local s
	-- joyas del árbol
	s = load() local spec, idx, eng = build.spec, {}, {} for i, id in ipairs(build.latestTree.jewelSlots) do idx[id] = i - 1 end
	for k = 1, 3 do local best for id in pairs(idx) do local n = spec.nodes[id] if n and not n.alloc and n.path and (not best or #n.path < #best.path or #n.path == #best.path and id < best.id) then best = n end end spec:AllocNode(best) eng[k] = best.id end
	local hs = {} for id, n in pairs(spec.allocNodes) do if n.type ~= "ClassStart" and n.type ~= "AscendClassStart" then hs[#hs + 1] = id end end
	local function joyas(f) return function(c) c.passives.hashes = hs c.jewels = {
		{ id = "j1", name = "Grim Eye", typeLine = "Ruby", baseType = "Ruby", frameType = 2, ilvl = 70, inventoryId = "PassiveJewels", x = idx[eng[1]], explicitMods = { "+10% to Fire Resistance" }, properties = {} },
		{ id = "j2", name = "Dire Spark", typeLine = "Time-Lost Sapphire", baseType = "Time-Lost Sapphire", frameType = 2, ilvl = 70, inventoryId = "PassiveJewels", x = idx[eng[2]], explicitMods = { "Notable Passive Skills in Radius also grant 5% increased maximum Life" }, properties = { { name = "Radius", values = { { "Large", 0 } } } } },
		{ id = "j3", name = "", typeLine = "Healthy Emerald", baseType = "Emerald", frameType = 1, ilvl = 70, inventoryId = "PassiveJewels", x = idx[eng[3]], explicitMods = { "+7% to Cold Resistance" }, properties = {} } } if f then f(c.jewels) end end end
	local function vida() return build.calcsTab.mainOutput.Life end
	s = load(function(c) c.passives.hashes = hs end) local f0, c0, v0 = res(s, "Fire"), res(s, "Cold"), vida()
	s = load(joyas()) local f1, c1, v1 = res(s, "Fire"), res(s, "Cold"), vida() check("las tres joyas suman", near(f1, f0 + 10) and near(c1, c0 + 7) and v1 > v0 and #s.notes == 0, v0 .. " a " .. v1 .. " " .. table.concat(s.notes, "; "))
	local nj = 0 for _, g in ipairs(s.gear) do if g.node and g.cur then nj = nj + 1 end end check("las joyas se ven en Equipo", nj == 3, nj)
	for name, f in pairs({ ["sin frameType"] = function(l) for _, j in ipairs(l) do j.frameType, j.rarity = nil, "Rare" end l[3].rarity = "Magic" end, ["con frameTypeId"] = function(l) for _, j in ipairs(l) do j.frameType, j.frameTypeId = nil, "Rare" end l[3].frameTypeId = "Magic" end, ["mágica sin baseType"] = function(l) l[3].baseType = nil end, ["sin inventoryId"] = function(l) for _, j in ipairs(l) do j.inventoryId = nil end end }) do
		s = load(joyas(f)) check("joyas: " .. name, near(res(s, "Fire"), f1) and near(res(s, "Cold"), c1) and near(vida(), v1), table.concat(s.notes, "; ")) end
	s = load(joyas(function(l) l[1].typeLine, l[1].baseType = "Joya Inventada", "Joya Inventada" end)) check("joya desconocida: suma y avisa", near(res(s, "Fire"), f1) and #s.notes == 1, s.notes[1])
	s = load(joyas(function(l) l[1].x = 0 for i, id in ipairs(build.latestTree.jewelSlots) do if not spec.allocNodes[id] then l[1].x = i - 1 end end end)) check("joya en un engaste sin asignar avisa", #s.notes == 1 and s.notes[1]:find("sin asignar"), s.notes[1])
	-- árbol: probar una pasiva da lo mismo que tenerla
	s = load(joyas()) local td = call("treeData") check("datos del árbol", #td.nodes > 4500 and #td.lines > 4500, #td.nodes)
	local st = call("treeState") check("estado del árbol", #st.cur.alloc >= #hs and #st.cur.jewels == 3 and st.goal == nil and not st.cur.trial, #st.cur.alloc)
	local target for id, n in pairs(build.spec.nodes) do if n.type == "Notable" and not n.alloc and not n.ascendancyName and n.path and #n.path > 1 and table.concat(n.sd, "\n"):find("%d+%% increased maximum Life") and (not target or #n.path < #target.path) then target = n end end
	local q = json.encode({ id = target.id, side = "cur", mode = 0 }) local way, eff = call("treePath", q), call("treeEffect", q) local pasos = #way.ids
	local lr for _, r in ipairs(eff.rows) do if r.stat == "Life" then lr = r end end
	local cl = call("treeClick", q) check("probar una pasiva la asigna con su camino", cl and cl.state.cur.trial.add == pasos and cl.state.cur.trial.del == 0, pasos) local v2, e2 = vida(), build.calcsTab.mainOutput.TotalEHP
	check("la ficha anticipa el cambio", lr and near(lr.goal, math.floor(v2)) and v2 > v1, lr and lr.goal)
	s = load(function(c) joyas()(c) c.passives.hashes = { unpack(hs) } for _, id in ipairs(way.ids) do table.insert(c.passives.hashes, id) end end) for _, id in ipairs(way.ids) do if build.spec.nodes[id].isAttribute then build.spec:SwitchAttributeNode(id, 1) end end build.spec:BuildAllDependsAndPaths() build.buildFlag = true wipeGlobalCache() build.calcsTab:BuildOutput() check("probar = tenerla de verdad", near(vida(), v2) and near(build.calcsTab.mainOutput.TotalEHP, e2), vida() .. "/" .. v2)
	s = load(joyas()) call("treeClick", q) cl = call("treeReset") check("volver al árbol real deja todo igual", near(vida(), v1) and not cl.state.cur.trial and #cl.state.cur.jewels == 3, vida())
	local dif2, vistas = {}, 0
	for id, n in pairs(build.spec.nodes) do if vistas < 12 and n.type == "Notable" and not n.alloc and n.path and not n.ascendancyName and #n.path <= 8 then
		vistas = vistas + 1 local q2 = json.encode({ id = id, side = "cur", mode = vistas % 3 }) local f = call("treeEffect", q2) call("treeClick", q2) local o = build.calcsTab.mainOutput
		for _, r in ipairs(f.rows) do if type(o[r.stat]) == "number" and (r.stat == "Life" or r.stat == "Mana" or r.stat == "EnergyShield" or r.stat == "Str") and not near(math.floor(r.goal), math.floor(o[r.stat])) then dif2[#dif2 + 1] = n.dn .. " " .. r.stat .. " " .. r.goal .. "/" .. o[r.stat] end end
		call("treeReset") end end
	check("la ficha anticipa bien doce pasivas", vistas == 12 and #dif2 == 0 and near(vida(), v1), vistas .. " " .. table.concat(dif2, "; "))
	local at for id, n in pairs(build.spec.allocNodes) do if n.isAttribute then at = n end end local i0 = build.calcsTab.mainOutput.Int
	cl = call("treeClick", json.encode({ id = at.id, side = "cur", mode = 0, option = build.spec:GetAttributeIndexForNodeId(at.id, "Intelligence") })) check("cambiar un atributo", cl and build.calcsTab.mainOutput.Int > i0, i0 .. " a " .. build.calcsTab.mainOutput.Int) call("treeReset")
	local far for id, n in pairs(build.spec.nodes) do if n.ascendancyName == "Titan" and n.type == "Notable" then far = n end end local _, why = call("treeClick", json.encode({ id = far.id, side = "cur", mode = 0 })) check("otra ascendencia: avisa y no cambia", why and why:find("camino") and near(vida(), v1), why)
	-- guardar como meta
	s = load(joyas()) local xml = call("saveAsGoal").xml s = call("goal", xml) local dif = {}
	for _, r in ipairs(s.stats) do if not near(r.cur, r.goal) then dif[#dif + 1] = r.stat end end check("guardado como meta: todos los números iguales", s.hasGoal and #dif == 0 and #s.stats > 20, #s.stats .. " " .. table.concat(dif, ","))
	check("guardado como meta: mismo árbol y equipo", s.tree.common == s.tree.goal and s.tree.cur == s.tree.goal and #s.tree.missing == 0) local jm = 0 for _, g in ipairs(s.gear) do if g.node and g.goal then jm = jm + 1 end end check("guardado como meta: con sus joyas", jm == 3, jm) call("clearGoal")
	-- armas copiadas
	local arma = "Item Class: Quarterstaves\nRarity: Rare\nSoul Spiker\nGothic Quarterstaff\n--------\nQuarterstaff\n--------\nItem Level: 70\n--------\nAdds 27 to 52 Physical Damage\n151% increased Physical Damage\n"
	s = load(function(c) table.insert(c.equipment, { id = "w2", frameType = 2, name = "Palo Dos", typeLine = "Gothic Quarterstaff", inventoryId = "Weapon2", ilvl = 60, properties = {}, implicitMods = {}, explicitMods = {} }) end)
	local a1 = call("item", arma) local a2 = call("item", (arma:gsub("Rarity: Rare\n", "Rarity: Rare\nYou cannot use this item. Its stats will be ignored\n--------\n")))
	check("aviso del juego: no se toma como nombre", a2 and a2.item.name == "Soul Spiker" and a2.unusable and not a1.unusable, a2 and a2.item.name) check("aviso del juego: mismos números", a2 and #a1.slots == #a2.slots and near(a1.slots[1].effect.dps, a2.slots[1].effect.dps) and a1.slots[1].effect.dps > 0, a1.slots[1].effect.dps)
	check("un arma se prueba en los dos sets", #a1.slots == 2 and a1.slots[2].slot == "Weapon 1 Swap" and a1.slots[2].effect.dps > 0, #a1.slots)
	local g1 = build.skillsTab.socketGroupList[build.mainSocketGroup] g1.set1 = false wipeGlobalCache() build.calcsTab:BuildOutput() a1 = call("item", arma) local hay = 0 for _, x in ipairs(a1.slots) do if #x.rows > 0 then hay = hay + 1 end end check("habilidad solo del set 2: el arma igual muestra cambios", hay == #a1.slots and hay > 0, hay) g1.set1 = nil
end, debug.traceback)
if not ok then check("sin errores internos", false, e) end
OUTF:write("TOTAL ", good, " bien, ", bad, " mal\n") OUTF:close()
