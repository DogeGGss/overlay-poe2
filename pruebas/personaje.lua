-- Lo que reportaron los primeros usuarios: resistencias, pecho, Kalandra, sets, daño por habilidad y Squire
local OUTF = io.open(OUT .. "personaje.txt", "w")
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
	local base = load()
	check("nivel 62 usa la estimación de PoB", base.penalty ~= -60, base.penalty)
	local s = load(function(c) c.level = 90 end) check("nivel 90 usa -60 aunque falten puntos", s.penalty == -60 and res(s, "Fire") == res(base, "Fire") - 60 - base.penalty, s.penalty)
	call("penalty", "-40") s = load(function(c) c.level = 90 end) check("la penalización elegida a mano manda", s.penalty == -40) call("penalty", "-60")
	base = load() local cold = res(base, "Cold")
	-- pecho
	for name, f in pairs({
		["sin frameType, con rarity"] = function(x) x.frameType, x.rarity = nil, "Rare" end, ["sin frameType, con frameTypeId"] = function(x) x.frameType, x.frameTypeId = nil, "Rare" end,
		["sin nada de rareza"] = function(x) x.frameType = nil end, ["frameType nuevo"] = function(x) x.frameType = 27 end, ["nombre con prefijo"] = function(x) x.typeLine = "Exceptional " .. x.typeLine end,
		["base que PoB no conoce"] = function(x) x.typeLine = "Base Inventada" end, ["sin ilvl"] = function(x) x.ilvl = nil end,
		["único que PoB no conoce"] = function(x) x.frameType, x.name = 3, "Pecho Inventado" end, ["modificadores como objetos"] = function(x) for i, l in ipairs(x.explicitMods) do x.explicitMods[i] = { description = l } end end,
	}) do s = load(function(c) f(item(c, "BodyArmour")) end) check("pecho: " .. name, near(res(s, "Cold"), cold) and #s.gear == #base.gear, res(s, "Cold") .. "/" .. cold .. " " .. table.concat(s.notes, "; ")) end
	s = load(function(c) item(c, "BodyArmour").typeLine = "Base Inventada" end) check("la base desconocida avisa", #s.notes == 1 and s.notes[1]:find("Pecho"), s.notes[1])
	s = load(function(c) item(c, "BodyArmour").properties = 5 end) check("un ítem roto no impide leer el resto y avisa", #s.gear >= #base.gear - 1 and #s.notes >= 1, s.notes[1])
	check("un personaje sano no da avisos", #base.notes == 0, table.concat(base.notes, "; "))
	-- Kalandra
	for _, id in ipairs({ "Ring", "Ring2" }) do
		local other = id == "Ring" and "Ring2" or "Ring"
		local function prep(c) local o = item(c, other) o.explicitMods, o.implicitMods, o.typeLine = { "+20% to Fire Resistance" }, {}, "Iron Ring" end
		local function empty(c) prep(c) local _, i = item(c, id) table.remove(c.equipment, i) end
		local alone = res(load(empty), "Fire")
		s = load(function(c) prep(c) local x = item(c, id) x.name, x.typeLine, x.frameType, x.implicitMods, x.explicitMods = "Kalandra's Touch", "Ring", 3, {}, { "Reflects opposite Ring" } end)
		local shown for _, g in ipairs(s.gear) do if g.cur and g.cur.name == "Kalandra's Touch" then shown = g.cur.reflects end end
		check("Kalandra en " .. id .. " duplica el otro anillo", near(res(s, "Fire"), alone + 20), res(s, "Fire") .. "/" .. alone .. "+20")
		check("Kalandra en " .. id .. " muestra qué copia", shown and table.concat(shown.mods, " "):find("20%% to Fire") ~= nil)
	end
	-- campaña y auras
	local fire = res(base, "Fire")
	s = load(function(c) table.insert(c.passives.hashes, 49123) c.passives.quest_stats = { "+10% to [Resistances|Fire Resistance]" } end) check("recompensa en el árbol: se cuenta una vez", near(res(s, "Fire"), fire + 10) and #s.notes == 0, res(s, "Fire") .. "/" .. fire)
	s = load(function(c) c.passives.quest_stats = { "+10% to [Resistances|Fire Resistance]", "+30 to [Spirit|Spirit]" } end) check("recompensa fuera del árbol: se suma y avisa", near(res(s, "Fire"), fire + 10) and #s.notes == 1, res(s, "Fire") .. " " .. tostring(s.notes[1]))
	s = load() check("la suma no queda pegada al volver a cargar", near(res(s, "Fire"), fire))
	s = load(function(c) table.insert(c.skills, gem("Purity of Fire", 15)) end) check("un aura propia suma resistencia", res(s, "Fire") > fire, res(s, "Fire"))
	s = load(function(c) table.insert(c.skills, gem("Gema Inventada", 5)) table.insert(c.passives.hashes, 65001) end) check("gema y pasiva desconocidas avisan", #s.notes == 2, table.concat(s.notes, "; "))
	-- árbol
	s = load(function(c) for id in pairs(main:LoadTree(latestTreeVersion).nodes) do if id == 48343 or id == 57906 then table.insert(c.passives.hashes, id) end end end)
	local sum for _, r in ipairs(s.treeStats) do if r.text == "#% increased maximum Life" then sum = r.cur end end
	local want = 0 for _, n in pairs(build.spec.allocNodes) do for _, l in ipairs(n.sd or {}) do local v = l:match("^(%d+)%% increased maximum Life$") if v then want = want + v end end end
	check("el árbol suma pasivas iguales", sum and sum == want and want >= 10, tostring(sum) .. "/" .. want)
	s = load(function(c) for i = 1, 3 do table.remove(c.passives.hashes, 1) end end) check("pasivas sueltas avisan", #s.notes <= 1, table.concat(s.notes, "; "))
	-- meta de ejemplo y daño por habilidad: igual que eligiéndola en PoB
	local function read(f) local x = assert(io.open(f, "rb")) local t = x:read("*a") x:close() return t end
	call("goal", read(APP .. "/ejemplos/meta.xml")) s = load()
	local list, err, t = call("skills") check("daño de cada habilidad", list and #list.list >= 3, t or #list.list)
	for _, r in ipairs(list.list) do if r.cur and r.goal then
		local x = call("skill", r.name) local a, b = build.calcsTab.mainOutput, nil
		for _, st in ipairs(x.all) do if st.k == "TotalDPS" then b = st end end
		check("igual que elegir " .. r.name, near(r.cur.hit, a.AverageDamage) and (not b or near(r.cur.dps, (a.CombinedDPS or 0) > 0 and a.CombinedDPS or b.cur)), r.cur.dps .. " meta " .. r.goal.dps)
	end end
	call("skill", "") local before = json.encode(call("snapshot").stats) call("skills") call("sets") call("squire") check("calcular los extras no cambia lo elegido", json.encode(call("snapshot").stats) == before)
	-- sets de armas
	s = load(function(c)
		c.equipment[#c.equipment + 1] = { id = "w2", frameType = 2, name = "Palo Dos", typeLine = item(c, "Weapon").typeLine, inventoryId = "Weapon2", ilvl = 60, properties = {}, implicitMods = {}, explicitMods = { "+30% to Fire Resistance", "Adds 50 to 90 Physical Damage" } }
		c.passives.specialisations.set2 = hojas(json.decode(json.encode(c)), 1) for i = #c.passives.hashes, 1, -1 do if c.passives.hashes[i] == c.passives.specialisations.set2[1] then table.remove(c.passives.hashes, i) end end
	end)
	local sets, e2, t2 = call("sets") check("dos sets leídos", sets and sets.cur.sets[1].main and sets.cur.sets[2].main and sets.cur.sets[2].main.name == "Palo Dos", t2)
	check("pasivas propias del set 2", sets.cur.sets[1].points == 0 and sets.cur.sets[2].points == 1, sets.cur.sets[2].points)
	local fr for _, r in ipairs(sets.cur.rows) do if r.stat == "FireResist" then fr = r end end
	check("cambiar de set muestra +30 de fuego", fr and near(fr.goal - fr.cur, 30), fr and fr.cur .. " a " .. fr.goal)
	local s1 = {} for _, r in ipairs(sets.cur.rows) do s1[r.stat] = r end
	build.itemsTab.activeItemSet.weaponSet = 2 wipeGlobalCache() build.calcsTab:BuildOutput() local o2 = build.calcsTab.mainOutput
	check("set 2 = PoB con el set 2 puesto", near(math.floor(s1.FireResist.goal), math.floor(o2.FireResist)) and near(o2.TotalEHP and math.floor(o2.TotalEHP), s1.TotalEHP and s1.TotalEHP.goal and math.floor(s1.TotalEHP.goal) or math.floor(o2.TotalEHP or 0)))
	-- Squire
	check("sin Squire no aparece", not call("squire").has and not s.squire)
	local function squire(c)
		c.skills[#c.skills + 1] = gem("Summon Squire", 19, { gem("Earthquake", 12), gem("Shield Wall", 9) })
		local function it(base, inv, mods) return { id = "sq" .. inv, frameType = 2, name = "Del Squire", typeLine = base, inventoryId = "MercenaryCompanion" .. inv, ilvl = 60, properties = {}, implicitMods = {}, explicitMods = mods } end
		c.squire = { it("Wooden Club", "Weapon", { "Adds 20 to 30 Physical Damage" }), it("Splintered Tower Shield", "Offhand", {}), it("Linen Wraps", "Gloves", { "+25% to Cold Resistance" }) }
	end
	s = load(squire) check("detecta al Squire", s.squire == true, table.concat(s.notes, "; ")) check("su equipo no pisa el tuyo", near(res(s, "Cold"), cold) and #s.gear == #base.gear)
	local q, e3, t3 = call("squire") check("Squire calculado", q and q.has and q.inCur, t3)
	check("equipo del Squire", #q.gear == 3, #q.gear) check("habilidades del Squire", #q.skills >= 2, #q.skills) check("nivel del Squire", q.level == 61, q.level)
	for _, x in ipairs(q.skills) do check("  " .. x.name, x.cur and x.cur.hit ~= nil, x.cur and x.cur.hit .. " / " .. x.cur.dps) end
	local cr for _, r in ipairs(q.resist) do if r.id == "Cold" then cr = r.cur end end
	-- contra PoB eligiendo la gema del Squire
	for gi, g in ipairs(build.skillsTab.socketGroupList) do if g.gemList[1].skillId == "SquireCompanionPlayer" then build.mainSocketGroup = gi end end
	wipeGlobalCache() build.calcsTab:BuildOutput() local m = build.calcsTab.mainEnv.minion
	check("Squire = PoB eligiendo su gema", m and near(m.output.ColdResist, cr.val) and near(m.output.AverageDamage, q.skills[1].cur.hit) or false, m and tostring(m.output.ColdResist) .. "/" .. cr.val .. " " .. tostring(m.output.AverageDamage))
	s = load(function(c) squire(c) table.remove(c.squire, 1) end) local q2 = call("squire") check("sin arma del Squire no se rompe", q2 and q2.has)
	s = load(function(c) squire(c) c.squire = nil end) q2 = call("squire") check("Squire sin lista de equipo", q2 and q2.has and #q2.gear >= 0, #q2.gear)
	s = load() check("al sacarlo, desaparece", not s.squire)
end, debug.traceback)
if not ok then check("sin errores internos", false, e) end
OUTF:write("TOTAL ", good, " bien, ", bad, " mal\n") OUTF:close()
