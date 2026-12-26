-- Puente entre la app y el motor de Path of Building 2.
-- Aquí no hay fórmulas del juego: todos los números salen de PoB.
arg = {}
package.path = "../runtime/lua/?.lua;../runtime/lua/?/init.lua;" .. package.path
package.cpath = "../runtime/?.dll;" .. package.cpath
io.read = function() return nil end
print = function() end

-- PoB vuelve a leer algunos módulos en cada cálculo. Se guardan ya compilados, y si el antivirus tiene un archivo tomado se reintenta
local ffi = require "ffi"
ffi.cdef [[void Sleep(unsigned long ms);]]
local readFile, compiled = loadfile, {}
function loadfile(name)
	if compiled[name] then return compiled[name] end
	local f, err = readFile(name)
	for _ = 1, 25 do
		if f or not tostring(err):find("cannot open", 1, true) or tostring(err):find("No such file", 1, true) then break end
		ffi.C.Sleep(20)
		f, err = readFile(name)
	end
	if f and tostring(name):find("^Modules/Calc") then compiled[name] = f end
	return f, err
end

-- PoB deja acumular hasta cuatro veces su memoria antes de limpiar. Aquí se comparte la PC con el juego: se limpia antes
local gc = collectgarbage
function collectgarbage(what, v) return gc(what, what == "setpause" and 130 or v) end

local realPrintf
dofile("HeadlessWrapper.lua")
Inflate = OV_Inflate or Inflate
Deflate = OV_Deflate or Deflate
ConPrintf = function() end
if __mainObject__.promptMsg then error(tostring(__mainObject__.promptMsg)) end

local dkjson = require "dkjson"
local helpers = LoadModule("Classes/CompareCalcsHelpers")
local goal, goalConfig, ownConfig, currentLoaded
local useGoalConfig, wantedSkill, penalty = true, nil, nil

local function clean(s)
	if s == nil then return "" end
	s = tostring(s):gsub("%^x%x%x%x%x%x%x", ""):gsub("%^%d", "")
	return s
end
local function num(v)
	if type(v) ~= "number" or v ~= v then return nil end
	if v == math.huge then return 1e15 elseif v == -math.huge then return -1e15 end
	return v
end

---------------------------------------------------------------- nombres en español
local ES = {
	Toughness = "Dureza", 	AverageHit = "Golpe promedio", AverageDamage = "Daño promedio", AverageBurstDamage = "Daño promedio de ráfaga", WarcryCastTime = "Tiempo de grito", ChannelTime = "Tiempo de canalización",
	HitSpeed = "Golpes por segundo", PreEffectiveCritChance = "Prob. de crítico", CritChance = "Prob. de crítico efectiva", CritMultiplier = "Multiplicador de crítico", HitChance = "Prob. de acertar",
	AccuracyHitChanceUncapped = "Prob. de acertar sin tope", TotalDPS = "DPS de golpes", TotalDot = "DPS de daño en el tiempo", WithDotDPS = "DPS total con daño en el tiempo", BleedDPS = "DPS de sangrado",
	IgniteDPS = "DPS de ignición", PoisonDPS = "DPS de veneno", WithBleedDPS = "DPS total con sangrado", WithIgniteDPS = "DPS total con ignición", WithPoisonDPS = "DPS total con veneno", TotalDotDPS = "DPS total en el tiempo",
	CullingDPS = "DPS por remate", CombinedDPS = "DPS combinado", CombinedAvg = "Daño total combinado", FullDPS = "DPS completo", Cooldown = "Enfriamiento", AreaOfEffectRadiusMetres = "Radio de área",
	ManaCost = "Costo de maná", ManaPerSecondCost = "Costo de maná por segundo", LifeCost = "Costo de vida", ESCost = "Costo de escudo", ReloadTime = "Tiempo de recarga", FiringRate = "Cadencia de disparo", ActiveMinionLimit = "Límite de esbirros",
	Str = "Fuerza", ReqStr = "Fuerza requerida", Dex = "Destreza", ReqDex = "Destreza requerida", Int = "Inteligencia", ReqInt = "Inteligencia requerida",
	TotalEHP = "Aguante efectivo (EHP)", PhysicalMaximumHitTaken = "Golpe físico máximo", FireMaximumHitTaken = "Golpe de fuego máximo", ColdMaximumHitTaken = "Golpe de hielo máximo", LightningMaximumHitTaken = "Golpe de rayo máximo", ChaosMaximumHitTaken = "Golpe de caos máximo",
	Spirit = "Espíritu total", SpiritUnreserved = "Espíritu libre", SpiritUnreservedPercent = "Espíritu libre (%)", Life = "Vida total", ["Spec:LifeInc"] = "Vida aumentada del árbol", LifeUnreserved = "Vida libre", LifeRecoverable = "Vida recuperable", LifeUnreservedPercent = "Vida libre (%)",
	LifeRegenRecovery = "Regeneración de vida", LifeLeechGainRate = "Vida por robo y golpe /s", LifeLeechGainPerHit = "Vida por golpe",
	Mana = "Maná total", ["Spec:ManaInc"] = "Maná aumentado del árbol", ManaUnreserved = "Maná libre", ManaUnreservedPercent = "Maná libre (%)", ManaRegenRecovery = "Regeneración de maná", ManaLeechGainRate = "Maná por robo y golpe /s", ManaLeechGainPerHit = "Maná por golpe",
	EnergyShield = "Escudo de energía", EnergyShieldRecoveryCap = "Escudo recuperable", ["Spec:EnergyShieldInc"] = "Escudo aumentado del árbol", EnergyShieldRegenRecovery = "Regeneración de escudo", EnergyShieldLeechGainRate = "Escudo por robo y golpe /s", EnergyShieldLeechGainPerHit = "Escudo por golpe",
	Ward = "Guarda rúnica", WardRegenRecovery = "Regeneración de guarda", sharedGuardAbsorb = "Protección", Rage = "Furia", TotalBuildDegen = "Pérdida total /s", TotalNetRegen = "Recuperación neta", NetLifeRegen = "Recuperación neta de vida", NetManaRegen = "Recuperación neta de maná", NetEnergyShieldRegen = "Recuperación neta de escudo",
	Evasion = "Evasión", ["Spec:EvasionInc"] = "Evasión aumentada del árbol", EvadeChance = "Prob. de evadir", MeleeEvadeChance = "Prob. de evadir cuerpo a cuerpo", ProjectileEvadeChance = "Prob. de evadir proyectiles", SpellEvadeChance = "Prob. de evadir hechizos", SpellProjectileEvadeChance = "Prob. de evadir proyectiles mágicos",
	DeflectionRating = "Desvío", DeflectChance = "Prob. de desviar", Armour = "Armadura", ["Spec:ArmourInc"] = "Armadura aumentada del árbol", PhysicalDamageReduction = "Reducción de daño físico",
	EffectiveBlockChance = "Prob. de bloqueo", EffectiveSpellBlockChance = "Prob. de bloquear hechizos", FireResist = "Resistencia al fuego", ColdResist = "Resistencia al hielo", LightningResist = "Resistencia a rayos", ChaosResist = "Resistencia al caos",
	EffectiveMovementSpeedMod = "Velocidad de movimiento", MovementSpeedWhileUsingSkill = "Velocidad al usar habilidad", PresenceRadiusMetres = "Radio de presencia",
}
local LABEL_ES = { ["Attack Rate"] = "Ataques por segundo", ["Cast Rate"] = "Lanzamientos por segundo", ["Effective Trigger Rate"] = "Activaciones por segundo", ["Attack/Cast Rate"] = "Usos por segundo", ["Elemental Max Hit"] = "Golpe elemental máximo", ["Life Recovery"] = "Recuperación de vida", ["Mana Recovery"] = "Recuperación de maná", ["ES Recovery"] = "Recuperación de escudo" }

local function category(stat)
	if stat:match("^Req") or stat == "Str" or stat == "Dex" or stat == "Int" or stat == "Devotion" or stat == "Tribute" then return "Atributos" end
	if stat:match("Cost$") then return "Costos" end
	if stat:match("Resist") then return "Resistencias" end
	if stat == "TotalEHP" or stat:match("MaximumHitTaken") then return "Aguante" end
	if stat:match("^Net") or stat:match("Regen") or stat:match("Leech") or stat == "TotalBuildDegen" then return "Recuperación" end
	if stat:match("Evasion") or stat:match("Evade") or stat:match("Deflect") or stat:match("Armour") or stat:match("Block") or stat:match("Dodge") or stat:match("Suppression") or stat == "PhysicalDamageReduction" then return "Mitigación" end
	if stat:match("^Spec:") or stat:match("^Life") or stat:match("^Mana") or stat:match("^EnergyShield") or stat:match("^Spirit") or stat:match("^Ward") or stat:match("^Rage") or stat:match("ightguard") or stat == "sharedGuardAbsorb" then return "Vida y recursos" end
	if stat:match("Movement") or stat == "PresenceRadiusMetres" then return "Movimiento" end
	return "Daño"
end

local nodeStats
local notes, lost = {}, {} -- avisos de lectura y pasivas que PoB no pudo conectar
---------------------------------------------------------------- estadísticas
local function flagsOf(actor)
	return actor and actor.mainSkill and actor.mainSkill.activeEffect and actor.mainSkill.activeEffect.statSet and actor.mainSkill.activeEffect.statSet.skillFlags or {}
end
local function valueOf(out, sd)
	local v = out and out[sd.stat]
	if sd.childStat then v = type(v) == "table" and v[sd.childStat] or nil end
	if type(v) ~= "number" then return nil end
	return v
end
local function visible(sd, out, flags)
	if not out or not sd.stat then return false end
	if sd.flag and not flags[sd.flag] then return false end
	if sd.notFlag and flags[sd.notFlag] then return false end
	local v = valueOf(out, sd)
	if not v then return false end
	if sd.condFunc then
		local ok, r = pcall(sd.condFunc, v, out)
		return ok and r and true or false
	end
	return v ~= 0
end
local function parseFmt(fmt)
	fmt = fmt or "d"
	local plus, prec, kind, suffix = fmt:match("^(%+?)%.?(%d*)([df])(.*)$")
	return kind == "f" and (tonumber(prec) or 0) or 0, clean((suffix or ""):gsub("%%%%", "%%")), plus == "+", kind == "d"
end
local function scaled(sd, v)
	if not v then return nil end
	v = v * ((sd.pc or sd.mod) and 100 or 1) - (sd.mod and 100 or 0)
	local dec, _, _, trunc = parseFmt(sd.fmt)
	if trunc then v = v >= 0 and math.floor(v + 1e-9) or math.ceil(v - 1e-9) end
	return num(v)
end
local statRowsMinion
local function statRows(curOut, curFlags, goalOut, goalFlags, onlyChanged, minion)
	local rows, seen = {}, {}
	for index, sd in ipairs(minion and build.minionDisplayStats or build.displayStats) do
		if sd.stat and sd.stat ~= "SkillDPS" and not sd.hideStat then
			local a, b = visible(sd, curOut, curFlags), visible(sd, goalOut, goalFlags)
			local key = sd.stat .. (sd.childStat or "")
			if (a or b) and not seen[key] then
				seen[key] = true
				local cur, gl = scaled(sd, valueOf(curOut, sd)), scaled(sd, valueOf(goalOut, sd))
				local dec, suffix, plus = parseFmt(sd.fmt)
				if not onlyChanged or math.abs((cur or 0) - (gl or 0)) >= 0.5 * 10 ^ -dec then
					rows[#rows + 1] = { id = (minion and "m" or "") .. index, stat = (minion and "Minion:" or "") .. sd.stat, cat = minion and "Esbirros" or category(sd.stat), label = LABEL_ES[sd.label] or ES[sd.stat] or sd.label, cur = cur, goal = gl, dec = dec, suffix = suffix, plus = plus, lower = sd.lowerIsBetter or false }
				end
			end
		end
	end
	if not minion then
		local ma, mb = curOut and curOut.Minion, goalOut and goalOut.Minion
		if ma or mb then for _, r in ipairs(statRowsMinion(ma, mb, onlyChanged)) do rows[#rows + 1] = r end end
	end
	return rows
end

-- Los esbirros tienen sus propias habilidades: se toman las marcas de la habilidad activa de cada uno
function statRowsMinion(a, b, onlyChanged)
	local function f(x) local e = x and x.calcsTab and x.calcsTab.mainEnv return flagsOf(e and e.minion) end
	return statRows(a, f(build), b, f(goal or build), onlyChanged, true)
end

---------------------------------------------------------------- habilidades
local function skillEntries(b)
	local list = {}
	if not b or not b.skillsTab then return list end
	for gi, group in ipairs(b.skillsTab.socketGroupList) do
		for si, skill in ipairs(group.displaySkillList or {}) do
			local ge = skill.activeEffect and skill.activeEffect.grantedEffect
			if ge and ge.name then list[#list + 1] = { name = ge.name, group = gi, index = si, enabled = group.enabled ~= false } end
		end
	end
	return list
end
local function mainSkillName(b)
	local env = b and b.calcsTab and b.calcsTab.mainEnv
	local ms = env and env.player and env.player.mainSkill
	return ms and ms.activeEffect and ms.activeEffect.grantedEffect and ms.activeEffect.grantedEffect.name or nil
end
local function selectSkill(b, name)
	for _, e in ipairs(skillEntries(b)) do
		if e.name == name and e.enabled then
			b.mainSocketGroup = e.group
			b.skillsTab.socketGroupList[e.group].mainActiveSkill = e.index
			return true
		end
	end
	return false
end
local function rebuild(b)
	wipeGlobalCache()
	b.outputRevision = (b.outputRevision or 1) + 1
	if b.calcsTab.input then
		b.calcsTab.input.skill_number = b.mainSocketGroup
		local g = b.skillsTab.socketGroupList[b.mainSocketGroup]
		if g then g.mainActiveSkillCalcs = g.mainActiveSkill end
	end
	b.calcsTab:BuildOutput()
	b.buildFlag = false
end

---------------------------------------------------------------- configuración compartida
local KEEP = { resistancePenalty = true, bandit = true, pantheonMajorGod = true, pantheonMinorGod = true }
local function applyConfig()
	if not currentLoaded or not ownConfig then return end
	local input = build.configTab.input
	wipeTable(input)
	for k, v in pairs(ownConfig) do input[k] = v end
	if useGoalConfig and goal then
		for k in pairs(input) do if not KEEP[k] then input[k] = nil end end
		for k, v in pairs(goal.configTab.input) do if not KEEP[k] then input[k] = v end end
	end
	if penalty then input.resistancePenalty = penalty end
	pcall(function() build.configTab:UpdateControls() end)
	build.configTab:BuildModList()
end
local function sync()
	if currentLoaded then applyConfig(); rebuild(build) end
	local name = wantedSkill or mainSkillName(goal) or mainSkillName(build)
	if name then
		if currentLoaded and mainSkillName(build) ~= name and selectSkill(build, name) then rebuild(build) end
		if goal and mainSkillName(goal) ~= name and selectSkill(goal, name) then rebuild(goal) end
	end
end

---------------------------------------------------------------- equipo
local SLOT_ES = { ["Weapon 1"] = "Arma", ["Weapon 2"] = "Mano izquierda", ["Weapon 1 Swap"] = "Arma (set 2)", ["Weapon 2 Swap"] = "Mano izquierda (set 2)", ["Weapon 1 Set 3"] = "Arma (set 3)", ["Weapon 2 Set 3"] = "Mano izquierda (set 3)", Helmet = "Casco", ["Body Armour"] = "Pecho", Gloves = "Guantes", Boots = "Botas", Amulet = "Amuleto", ["Ring 1"] = "Anillo izquierdo", ["Ring 2"] = "Anillo derecho", ["Ring 3"] = "Tercer anillo", Belt = "Cinturón", ["Flask 1"] = "Frasco de vida", ["Flask 2"] = "Frasco de maná" }
local function slotLabel(name)
	return SLOT_ES[name] or (name:gsub("^Charm", "Amuleto menor"):gsub("^Jewel %d+", "Joya"))
end
local itemInfo
function itemInfo(item, b, slotName)
	if not item then return nil end
	local mods, unread, reflects = {}, {}, nil
	for _, listName in ipairs({ "enchantModLines", "runeModLines", "implicitModLines", "explicitModLines" }) do
		for _, line in ipairs(item[listName] or {}) do
			local ok, shown = pcall(function() return item:CheckModLineVariant(line) end)
			if not ok or shown then
				mods[#mods + 1] = clean(itemLib.formatModLine and itemLib.formatModLine(line) or line.line)
				if line.extra and not mods[#mods]:find("Reflects opposite", 1, true) then unread[#unread + 1] = mods[#mods] end
			end
		end
	end
	-- Kalandra copia el otro anillo: PoB lo calcula y acá se muestra qué copia
	if b and (item.name or ""):match("Kalandra.s Touch") then
		local other = b.itemsTab.slots[slotName == "Ring 1" and "Ring 2" or "Ring 1"]
		other = other and b.itemsTab.items[other.selItemId]
		reflects = other and other ~= item and itemInfo(other) or nil
	end
	return { name = clean(item.title or item.name), base = clean(item.baseName), rarity = item.rarity, mods = mods, unread = unread, reflects = reflects, iid = item.id, u = (item.rarity == "UNIQUE" or item.rarity == "RELIC") and clean(item.title) or nil, b = item.base and item.base.name or item.baseName }
end
local function slotItem(b, slotName)
	local slot = b and b.itemsTab and b.itemsTab.slots[slotName]
	return slot and slot.selItemId and slot.selItemId ~= 0 and b.itemsTab.items[slot.selItemId] or nil
end
local function gearList()
	local list = {}
	for _, slot in ipairs(build.itemsTab.orderedSlots) do
		if not slot.nodeId then
			local a, b = currentLoaded and slotItem(build, slot.slotName), goal and slotItem(goal, slot.slotName)
			if a or b then list[#list + 1] = { slot = slot.slotName, label = slotLabel(slot.slotName), cur = itemInfo(a, build, slot.slotName), goal = itemInfo(b, goal, slot.slotName) } end
		end
	end
	-- Joyas del árbol: las del mismo engaste van juntas
	local ids, seen = {}, {}
	for _, b in ipairs({ currentLoaded and build or false, goal or false }) do
		for name, slot in pairs(b and b.itemsTab.slots or {}) do if slot.nodeId and not seen[name] and slotItem(b, name) and b.spec.allocNodes[slot.nodeId] then seen[name] = true ids[#ids + 1] = { name = name, id = slot.nodeId } end end
	end
	table.sort(ids, function(x, y) return x.id < y.id end)
	for i, s in ipairs(ids) do
		local a = currentLoaded and build.spec.allocNodes[s.id] and slotItem(build, s.name)
		local b = goal and goal.spec.allocNodes[s.id] and slotItem(goal, s.name)
		list[#list + 1] = { slot = s.name, label = "Joya del árbol " .. i, node = s.id, cur = itemInfo(a or nil, build, s.name), goal = itemInfo(b or nil, goal, s.name) }
	end
	return list
end

---------------------------------------------------------------- gemas y pasivas
local function groupsOf(b)
	local map, order, times = {}, {}, {}
	for gi, g in ipairs(b and b.skillsTab and b.skillsTab.socketGroupList or {}) do
		local main, gems = nil, { group = gi }
		local sets, count = {}, b.itemsTab:GetWeaponSetCount()
		for n = 1, count do if g["set" .. n] ~= false then sets[#sets + 1] = n end end
		if #sets > 0 and #sets < count then gems.set = (#sets == 1 and "Set " or "Sets ") .. table.concat(sets, " y ") end
		for i, gem in ipairs(g.gemList or {}) do
			local ge = gem.grantedEffect or (gem.gemData and gem.gemData.grantedEffect)
			local name = ge and ge.name or gem.nameSpec
			if name and name ~= "" then
				gems[#gems + 1] = { name = clean(name), level = gem.level, quality = gem.quality, support = ge and ge.support and true or false, icon = ge and ge.icon, color = ge and ge.color, i = i }
				if not main and not (ge and ge.support) then
					main, gems.icon, gems.color = clean(name), ge and ge.icon, ge and ge.color
					local lv = ge and ge.levels and ge.levels[gem.level or 1]
					gems.spirit = lv and lv.spiritReservationFlat
				end
			end
		end
		-- La misma habilidad puede estar en dos grupos
		if main then
			times[main] = (times[main] or 0) + 1
			gems.name = main
			local key = times[main] == 1 and main or main .. "\0" .. times[main]
			map[key] = gems; order[#order + 1] = key
		end
	end
	return map, order
end
local function gemList()
	local a, ao = groupsOf(currentLoaded and build or nil)
	local b, bo = groupsOf(goal)
	local rows, done = {}, {}
	local function add(name)
		if done[name] then return end
		done[name] = true
		local cur, gl, have, want = a[name], b[name], {}, {}
		for _, g in ipairs(cur or {}) do have[g.name] = g end
		for _, g in ipairs(gl or {}) do want[g.name] = g end
		local gems = {}
		local function at(g, group) return g and { g = group, i = g.i } or nil end
		for _, g in ipairs(gl or {}) do local c = have[g.name]; gems[#gems + 1] = { icon = g.icon, color = g.color, atCur = at(c, cur and cur.group), atGoal = at(g, gl.group), name = g.name, support = g.support, cur = c and c.level, goal = g.level, curQ = c and c.quality, goalQ = g.quality, state = c and "ok" or "falta" } end
		for _, g in ipairs(cur or {}) do if not want[g.name] then gems[#gems + 1] = { icon = g.icon, color = g.color, atCur = at(g, cur.group), name = g.name, support = g.support, cur = g.level, curQ = g.quality, state = goal and "sobra" or "ok" } end end
		local ref = gl or cur
		rows[#rows + 1] = { name = ref.name, again = name ~= ref.name or nil, icon = ref.icon, color = ref.color, spirit = ref.spirit, setCur = cur and cur.set, setGoal = gl and gl.set, inCur = cur ~= nil, inGoal = gl ~= nil, gems = gems }
	end
	for _, n in ipairs(bo) do add(n) end
	for _, n in ipairs(ao) do add(n) end
	return rows
end
local TYPE_ES = { Notable = "Notable", Keystone = "Piedra angular", Normal = "Menor", Socket = "Engaste de joya", AscendClassStart = "Inicio", ClassStart = "Inicio" }
local function nodeInfo(node)
	local stats = {}
	for _, s in ipairs(node.sd or {}) do stats[#stats + 1] = clean(s) end
	return { id = node.id, name = clean(node.dn), type = TYPE_ES[node.type] or node.type, asc = node.ascendancyName and true or false, stats = stats, icon = node.type ~= "Socket" and node.icon or nil }
end
local function treeDiff()
	local a, b = currentLoaded and build.spec.allocNodes or {}, goal and goal.spec.allocNodes or {}
	local missing, extra, ca, cb, common = {}, {}, 0, 0, 0
	local function counts(n) return n.type ~= "ClassStart" and n.type ~= "AscendClassStart" end
	for id, n in pairs(a) do if counts(n) then ca = ca + 1; if b[id] then common = common + 1 elseif goal then extra[#extra + 1] = nodeInfo(n) end end end
	for id, n in pairs(b) do if counts(n) then cb = cb + 1; if not a[id] then missing[#missing + 1] = nodeInfo(n) end end end
	local rank = { ["Piedra angular"] = 1, Notable = 2, ["Engaste de joya"] = 3 }
	local function order(x, y)
		local rx, ry = rank[x.type] or 4, rank[y.type] or 4
		if rx ~= ry then return rx < ry end
		if x.name ~= y.name then return x.name < y.name end
		return x.id < y.id
	end
	table.sort(missing, order); table.sort(extra, order)
	return { cur = ca, goal = cb, common = common, missing = missing, extra = extra }
end

-- Suma los textos de las pasivas: "10% increased X" dos veces es "20% increased X"
function nodeStats(nodes)
	local map, list = {}, {}
	for _, node in ipairs(nodes) do
		for _, raw in ipairs(node.sd or {}) do
			local line = clean(raw)
			local n = line:match("^[+-]?%d+%.?%d*") or line:match("^Gain (%d+%.?%d*)%% of")
			local key = n and line:gsub((n:gsub("%p", "%%%0")), "#", 1) or line
			if not map[key] then map[key] = { key = key, sum = 0, count = 0, value = n ~= nil, plus = n and n:sub(1, 1) == "+" or false }; list[#list + 1] = map[key] end
			map[key].count = map[key].count + 1
			if n then map[key].sum = map[key].sum + tonumber(n) end
		end
	end
	return list
end
local function treeStats()
	local rows, by = {}, {}
	for _, side in ipairs({ { "cur", currentLoaded and build or false }, { "goal", goal or false } }) do
		local sets = { [0] = {} }
		for _, node in pairs(side[2] and side[2].spec.allocNodes or {}) do
			if node.type ~= "ClassStart" and node.type ~= "AscendClassStart" then local m = node.allocMode or 0; sets[m] = sets[m] or {}; table.insert(sets[m], node) end
		end
		for m, nodes in pairs(sets) do
			for _, s in ipairs(nodeStats(nodes)) do
				local k = m .. s.key
				if not by[k] then by[k] = { set = m, text = s.key, value = s.value, plus = s.plus }; rows[#rows + 1] = by[k] end
				by[k][side[1]] = s.value and s.sum or s.count
			end
		end
	end
	table.sort(rows, function(x, y)
		if x.set ~= y.set then return x.set < y.set end
		if x.value ~= y.value then return x.value end
		if x.text ~= y.text then return x.text:gsub("^[^%a]+", "") < y.text:gsub("^[^%a]+", "") end
		return false
	end)
	return rows
end

---------------------------------------------------------------- foto completa
local function buildInfo(b)
	if not b then return nil end
	return { class = clean(b.spec.curClassName), asc = clean(b.spec.curAscendClassName), level = b.characterLevel, skill = mainSkillName(b) }
end
-- Una build puede traer varias etapas: árboles, equipos y gemas con nombre
local function stageParts()
	if not goal then return nil end
	local function part(order, sets, active)
		local p = { list = {}, sel = 0 }
		for i, id in ipairs(order) do
			local title = clean(sets[id].title or "")
			p.list[i] = title ~= "" and title or "Etapa " .. i
			if id == active then p.sel = i end
		end
		return p
	end
	local tree, ids = goal.treeTab, {}
	for i in ipairs(tree.specList) do ids[i] = i end
	return {
		tree = part(ids, tree.specList, tree.activeSpec),
		items = part(goal.itemsTab.itemSetOrderList, goal.itemsTab.itemSets, goal.itemsTab.activeItemSetId),
		skills = part(goal.skillsTab.skillSetOrderList, goal.skillsTab.skillSets, goal.skillsTab.activeSkillSetId),
		config = part(goal.configTab.configSetOrderList, goal.configTab.configSets, goal.configTab.activeConfigSetId),
	}
end
-- La lista principal es la del árbol; si hay un solo árbol, la del equipo o la de las gemas
local function mainPart(parts)
	for _, k in ipairs({ "tree", "items", "skills" }) do if parts and #parts[k].list > 1 then return parts[k], k end end
	return { list = {}, sel = 0 }, "tree"
end
local function resistRows(a, b)
	local rows = {}
	for _, e in ipairs({ { "Fire", "Fuego" }, { "Cold", "Hielo" }, { "Lightning", "Rayos" }, { "Chaos", "Caos" } }) do
		local function side(o)
			if not o then return nil end
			local v, miss = o[e[1] .. "Resist"] or 0, o["Missing" .. e[1] .. "Resist"] or 0
			return { val = num(v), max = num(v + miss), total = num(o[e[1] .. "ResistTotal"] or v), over = num(o[e[1] .. "ResistOverCap"] or 0), hit = num(o[e[1] .. "MaximumHitTaken"]), immune = e[1] == "Chaos" and o.ChaosInoculation and true or false }
		end
		rows[#rows + 1] = { id = e[1], label = e[2], cur = side(a), goal = side(b) }
	end
	return rows
end
local findSquire
local function warnings(b)
	local list, o, parts = {}, b and b.calcsTab.mainOutput, {}
	if not o then return list end
	local _, squireGroup = findSquire(b)
	local function ofSquire(source)
		for _, gem in ipairs(source and source.sourceGem and squireGroup and squireGroup.gemList or {}) do if gem == source.sourceGem then return true end end
		return false
	end
	for _, at in ipairs({ { "Str", "Fuerza" }, { "Dex", "Destreza" }, { "Int", "Inteligencia" } }) do
		local req, have = o["Req" .. at[1]] or 0, o[at[1]] or 0
		if type(req) == "number" and req > have and not ofSquire(o["Req" .. at[1] .. "Item"]) then parts[#parts + 1] = ("%d de %s"):format(math.ceil(req - have), at[2]) end
	end
	if #parts > 0 then list[#list + 1] = "Te faltan " .. table.concat(parts, ", ", 1, math.max(1, #parts - 1)) .. (#parts > 1 and " y " .. parts[#parts] or "") .. " para lo que llevas puesto" end
	if (o.SpiritUnreserved or 0) < 0 then list[#list + 1] = ("Te pasas %d de espíritu"):format(-o.SpiritUnreserved) end
	return list
end
local function findSquireAny() return (currentLoaded and findSquire(build) or goal and findSquire(goal)) and true or false end
local muted = false
local function snapshot()
	if muted then return nil end
	local a, b = currentLoaded and build.calcsTab.mainOutput or nil, goal and goal.calcsTab.mainOutput or nil
	local pa, pb = currentLoaded and build.calcsTab.mainEnv.player or nil, goal and goal.calcsTab.mainEnv.player or nil
	local names, seen = {}, {}
	for _, src in ipairs({ goal or false, currentLoaded and build or false }) do
		if src then for _, e in ipairs(skillEntries(src)) do if not seen[e.name] then seen[e.name] = true; names[#names + 1] = e.name end end end
	end
	local parts = stageParts()
	local stage = mainPart(parts)
	local all = {}
	local keys = {}
	for _, o in ipairs({ a or {}, b or {} }) do for k, v in pairs(o) do if type(k) == "string" and type(v) == "number" then keys[k] = true end end end
	for k in pairs(keys) do
		local x, y = a and num(a[k]), b and num(b[k])
		if (x or 0) ~= 0 or (y or 0) ~= 0 then all[#all + 1] = { k = k, cur = x, goal = y } end
	end
	table.sort(all, function(x, y) return x.k < y.k end)
	return {
		hasCur = currentLoaded or false, hasGoal = goal ~= nil, cur = buildInfo(currentLoaded and build or nil), goal = buildInfo(goal),
		skill = wantedSkill or mainSkillName(goal) or mainSkillName(currentLoaded and build or nil), skills = names, goalConfig = useGoalConfig,
		loadouts = stage.list, loadout = stage.sel, stages = parts,
		resist = resistRows(a, b), stats = statRows(a, flagsOf(pa), b, flagsOf(pb)), warnings = warnings(currentLoaded and build or nil),
		penalty = currentLoaded and (build.configTab.input.resistancePenalty or -60) or nil, penaltyFixed = penalty ~= nil,
		gear = gearList(), gems = gemList(), tree = treeDiff(), treeStats = treeStats(), notes = currentLoaded and notes or {}, lost = currentLoaded and lost or {}, squire = findSquireAny(), all = all, engine = launch.versionNumber or "?",
	}
end

---------------------------------------------------------------- lectura del personaje que manda GGG
-- Cada cosa que no se puede leer queda anotada: un ítem no debe desaparecer en silencio.
local RARITY = { normal = 0, magic = 1, rare = 2, unique = 3, relic = 9, foil = 9 }
local KNOWN_FRAME = { [0] = true, true, true, true, [9] = true, [10] = true, [11] = true, [12] = true, [13] = true, [14] = true }
local INV_ES = { Weapon = "Arma", Offhand = "Mano izquierda", Weapon2 = "Arma (set 2)", Offhand2 = "Mano izquierda (set 2)", Weapon3 = "Arma (set 3)", Offhand3 = "Mano izquierda (set 3)", Helm = "Casco", BodyArmour = "Pecho", Gloves = "Guantes", Boots = "Botas", Amulet = "Amuleto", Ring = "Anillo izquierdo", Ring2 = "Anillo derecho", Ring3 = "Tercer anillo", Belt = "Cinturón", PassiveJewels = "Joya del árbol", Flask = "Frasco" }
local STAND_IN = { Helm = "Helmet", BodyArmour = "Body Armour", Gloves = "Gloves", Boots = "Boots", Amulet = "Amulet", Ring = "Ring", Ring2 = "Ring", Ring3 = "Ring", Belt = "Belt", PassiveJewels = "Jewel" }
local function plain(s) return (tostring(s or ""):gsub("%[([^%]|]*)|?([^%]]*)%]", function(a, b) return b ~= "" and b or a end)) end
local function fixRarity(it)
	if KNOWN_FRAME[it.frameType or -1] then return end
	local text = tostring(it.rarity or it.frameTypeId or ""):lower()
	for word, id in pairs(RARITY) do if text:find(word, 1, true) then it.frameType = id end end
	if not KNOWN_FRAME[it.frameType or -1] then it.frameType = (it.name or "") ~= "" and 2 or 0 end
end
local function prepareItem(it, squire)
	it.name, it.typeLine, it.ilvl = it.name or "", it.typeLine or it.baseType or "", it.ilvl or 0
	local inv = tostring(it.inventoryId or ""):gsub("^MercenaryCompanion", "")
	local label = INV_ES[inv]
	if not label then return end
	if squire then label = label .. " del Squire" end
	fixRarity(it)
	for _, s in ipairs(type(it.socketedItems) == "table" and it.socketedItems or {}) do s.name, s.typeLine, s.ilvl = s.name or "", s.typeLine or s.baseType or "", s.ilvl or 0 fixRarity(s) end
	local function base(name) return name and data.getItemBase(sanitiseText(name)) and sanitiseText(name) or nil end
	local found = base(it.typeLine) or base(it.baseType)
	if not found then
		local best
		for name in pairs(data.itemBasesByName) do if it.typeLine:find(name, 1, true) and (not best or #name > #best) then best = name end end
		found = best
	end
	if found then
		if it.name ~= "" then it.typeLine = found end
		it.baseType = found
		return
	end
	-- La base más simple de esa ranura: solo hace falta para colgarle los modificadores, sin pedir atributos
	local kind, pick, low = STAND_IN[inv], nil, nil
	for name, list in pairs(kind and data.itemBasesByName or {}) do
		local b = list[1]
		if b.type == kind then
			local q = b.req or {}
			local cost = (q.level or 0) * 1000 + (q.str or 0) + (q.dex or 0) + (q.int or 0) + #(b.implicitLines or {}) * 1e6
			if not pick or cost < low or cost == low and name < pick then pick, low = name, cost end
		end
	end
	if pick then
		notes[#notes + 1] = ("%s: PoB no conoce la base %s. Cuento sus modificadores, pero no lo que aporta la base"):format(label, it.typeLine)
		if it.name == "" then it.name = it.typeLine end
		it.typeLine, it.implicitMods = pick, it.implicitMods or {}
		if it.frameType < 2 then it.frameType = 2 end
	else
		notes[#notes + 1] = ("%s: PoB no conoce %s y no lo cuenta"):format(label, it.typeLine)
	end
end
-- GGG manda el total de las recompensas de campaña; si el árbol no trae alguna, se suma la parte que falta
local function questRewards(stats)
	local want, have, order = {}, {}, {}
	local function add(to, line)
		line = plain(line):gsub("^%s+", ""):gsub("%s+$", "")
		local n = line:match("^[+-]?(%d+%.?%d*)")
		local key = n and line:gsub("^([+-]?)%d+%.?%d*", "%1#")
		if key and key:find("Resistance", 1, true) then
			if not want[key] and to == want then order[#order + 1] = key end
			to[key] = (to[key] or 0) + tonumber(n)
		end
	end
	for _, s in ipairs(stats) do for line in tostring(s):gmatch("[^\n]+") do add(want, line) end end
	for _, node in pairs(build.spec.allocNodes) do if node.isQuestReward then for _, line in ipairs(node.sd or {}) do add(have, clean(line)) end end end
	local missing = {}
	for _, key in ipairs(order) do local d = want[key] - (have[key] or 0) if d > 0 then missing[#missing + 1] = (key:gsub("#", tostring(d))) end end
	if #missing == 0 then return end
	local set = build.configTab.configSets[build.configTab.activeConfigSetId]
	set.customModsList = set.customModsList or {}
	table.insert(set.customModsList, { title = "Campaña", enabled = true, text = table.concat(missing, "\n") })
	build.configTab:BuildModList()
	build.buildFlag = true
	notes[#notes + 1] = "Sumé estas recompensas de campaña, que no venían en el árbol: " .. table.concat(missing, ", ")
end
-- PoB saca las pasivas que no llegan al inicio. Acá se dice cuáles y se marcan en el árbol
local function noteLost(ids)
	lost = {}
	local names, by = {}, {}
	for _, id in ipairs(ids) do
		local node = build.spec.nodes[id]
		if node and not build.spec.allocNodes[id] and node.type ~= "ClassStart" and node.type ~= "AscendClassStart" then
			lost[#lost + 1] = id
			local name = clean(node.dn) .. (node.ascendancyName and " (" .. node.ascendancyName .. ")" or "")
			if not by[name] then by[name] = 0 names[#names + 1] = name end
			by[name] = by[name] + 1
		end
	end
	if #lost == 0 then return end
	for i, n in ipairs(names) do names[i] = by[n] > 1 and by[n] .. " × " .. n or n end
	notes[#notes + 1] = (#lost == 1 and "PoB no pudo conectar 1 de tus pasivas y no la cuenta: " or ("PoB no pudo conectar %d de tus pasivas y no las cuenta: "):format(#lost)) .. table.concat(names, ", ")
end
-- Algunas pasivas de ascendencia son un casillero: la real depende de la opción elegida y ocupa el mismo lugar del árbol
local function fillVariants(ids, overrides)
	local spec, found, changed, wanted = build.spec, {}, false, {}
	local function options(parent)
		local r = {}
		for _, n in pairs(spec.nodes) do
			local v = n.variantRequirement
			if v and v.effectId and v.nodeId == parent then r[#r + 1] = n end
		end
		return r
	end
	local pending = {}
	for _, id in ipairs(ids) do
		local node = spec.nodes[id]
		local need = node and node.variantRequirement
		if need and spec.allocNodes[need.nodeId] and not spec.allocNodes[id] then
			pending[#pending + 1] = node
			local o = spec.hashOverrides[need.nodeId]
			local effect = o and o.variantEffectId or need.effectId
			local over = not effect and (overrides[tostring(id)] or overrides[id])
			if over then for _, n in ipairs(options(need.nodeId)) do if clean(n.dn) == over.name then effect = n.variantRequirement.effectId end end end
			wanted[need.nodeId] = wanted[need.nodeId] or effect
		end
	end
	for parent, effect in pairs(wanted) do
		local o = spec.hashOverrides[parent]
		if not (o and o.variantEffectId) then changed = spec:SwitchVariantNode(parent, effect) or changed end
	end
	for _, node in ipairs(pending) do
		local need = node.variantRequirement
		local effect, pick = wanted[need.nodeId], nil
		if effect and need.effectId == effect then pick = node
		elseif effect and not need.effectId then
			for _, n in ipairs(options(need.nodeId)) do
				if n.variantRequirement.effectId == effect and math.abs(n.x - node.x) < 1 and math.abs(n.y - node.y) < 1 then pick = n end
			end
		end
		if pick then
			found[node.id] = pick.id
			if not pick.alloc then pick.alloc, pick.allocMode, spec.allocNodes[pick.id], changed = true, 0, pick, true end
		end
	end
	if changed then spec:BuildAllDependsAndPaths() build.buildFlag = true end
	-- Si PoB la volvió a sacar, no cuenta como encontrada
	for id, real in pairs(found) do if not spec.allocNodes[real] then found[id] = nil end end
	return found
end
local function importChar(c)
	notes, lost = {}, {}
	for _, it in ipairs(c.equipment) do prepareItem(it) end
	for _, it in ipairs(c.squire or {}) do prepareItem(it, true) end
	for _, it in ipairs(c.jewels) do it.inventoryId = it.inventoryId or "PassiveJewels" prepareItem(it) end
	for _, s in ipairs(c.skills) do s.typeLine = s.typeLine or s.baseType or "" end
	local tab, known = build.importTab, main:LoadTree(latestTreeVersion).nodes
	local unknown = 0
	for _, id in ipairs(c.passives.hashes) do if not known[id] then unknown = unknown + 1 end end
	local which = {}
	for _, id in ipairs(c.passives.hashes) do if not known[id] then which[#which + 1] = id end end
	if unknown > 0 then notes[#notes + 1] = ("PoB no conoce %d de tus pasivas y no las cuenta (%s %s)"):format(unknown, unknown == 1 and "número" or "números", table.concat(which, ", ")) end
	-- Un ítem raro no debe impedir que se lea el resto
	local importItem, popup = tab.ImportItem, main.OpenMessagePopup
	tab.ImportItem = function(self, it, ...)
		local ok, err = pcall(importItem, self, it, ...)
		if not ok then notes[#notes + 1] = ("%s: PoB no pudo leer %s"):format(INV_ES[it.inventoryId] or "Ítem", it.name ~= "" and it.name or it.typeLine) end
	end
	main.OpenMessagePopup = function(_, title, text)
		if title == "Unrecognised Gems" then notes[#notes + 1] = "PoB no conoce estas gemas y no las cuenta: " .. clean(text):gsub("^[^\n]*\n", ""):gsub("\n", ", ") end
	end
	local ok, err = pcall(function() tab:ImportPassiveTreeAndJewels(c); tab:ImportItemsAndSkills(c) end)
	tab.ImportItem, main.OpenMessagePopup = nil, nil
	if tab.ImportItem ~= importItem then tab.ImportItem = importItem end
	if main.OpenMessagePopup ~= popup then main.OpenMessagePopup = popup end
	if not ok then error(err, 0) end
	for _, it in ipairs(c.equipment) do
		local slot = ({ Helm = "Helmet", BodyArmour = "Body Armour", Gloves = "Gloves", Boots = "Boots", Amulet = "Amulet", Ring = "Ring 1", Ring2 = "Ring 2", Belt = "Belt", Weapon = "Weapon 1" })[it.inventoryId]
		if slot and build.itemsTab.slots[slot].selItemId == 0 and not table.concat(notes, "\n"):find(INV_ES[it.inventoryId] .. ":", 1, true) then
			notes[#notes + 1] = ("%s: PoB no pudo leer %s y no lo cuenta"):format(INV_ES[it.inventoryId], it.name ~= "" and it.name or it.typeLine)
		end
	end
	local placed = {}
	for _, slot in pairs(build.itemsTab.slots) do local it = slot.nodeId and build.itemsTab.items[slot.selItemId] if it and it.uniqueID then placed[it.uniqueID] = build.spec.allocNodes[slot.nodeId] and 2 or 1 end end
	for _, it in ipairs(c.jewels) do
		local state = it.inventoryId == "PassiveJewels" and it.id and placed[it.id]
		if it.inventoryId == "PassiveJewels" and it.id and state ~= 2 then
			local socket = it.x and build.latestTree.jewelSlots[it.x + 1]
			notes[#notes + 1] = ("Joya del árbol: %s"):format((it.name ~= "" and it.name or it.typeLine) .. ((state or socket and not build.spec.allocNodes[socket]) and " está en un engaste sin asignar y no se cuenta" or ": PoB no pudo leerla y no la cuenta"))
		end
	end
	local all, out = {}, {}
	for _, id in ipairs(c.passives.hashes) do if known[id] then all[#all + 1] = id end end
	for _, list in pairs(c.passives.specialisations) do for _, id in ipairs(list) do if known[id] then all[#all + 1] = id end end end
	local found, seen = fillVariants(all, c.passives.skill_overrides), {}
	for _, id in ipairs(all) do if not found[id] and not seen[id] then seen[id] = true out[#out + 1] = id end end
	noteLost(out)
	questRewards(c.passives.quest_stats)
	-- PoB adivina el acto por los puntos de pasivas y se queda corto si guardaste puntos: a este nivel la campaña ya terminó
	if (c.level or 1) >= 65 then build.configTab.input.resistancePenalty = -60; build.configTab:BuildModList() end
end

---------------------------------------------------------------- acciones
local A = {}
function A.goal(xml)
	local entry = new("CompareEntry"):CompareEntry(xml, "Meta")
	if not entry.calcsTab or not entry.calcsTab.mainOutput then error("El archivo no parece una build de Path of Building 2") end
	goal, wantedSkill = entry, nil
	sync()
	return snapshot()
end
local function isBuildXml(xml) return xml:find("<PathOfBuilding2", 1, true) ~= nil end
function A.currentXml(xml)
	notes, lost = {}, {}
	if not isBuildXml(xml) then error("El archivo no parece una build de Path of Building 2") end
	loadBuildFromXML(xml, "Actual")
	local n, ids = 0, {}
	for nodes in xml:gmatch('<Spec%s[^>]-%f[%w]nodes="([^"]*)"') do
		n = n + 1
		if n == build.treeTab.activeSpec then for id in nodes:gmatch("%d+") do ids[#ids + 1] = tonumber(id) end end
	end
	noteLost(ids)
	currentLoaded, ownConfig = true, copyTable(build.configTab.input)
	sync()
	return snapshot()
end
function A.currentChar(json)
	local data, _, err = dkjson.decode(json)
	if err or type(data) ~= "table" then error("GGG devolvió datos que no se pudieron leer") end
	local c = data.character or data
	if type(c) ~= "table" or not c.passives or not c.equipment then error("GGG no devolvió el equipo o las pasivas del personaje") end
	c.jewels, c.skills = c.jewels or {}, c.skills or {}
	c.passives.specialisations, c.passives.skill_overrides = c.passives.specialisations or {}, c.passives.skill_overrides or {}
	c.passives.quest_stats, c.passives.jewel_data, c.passives.hashes = c.passives.quest_stats or {}, c.passives.jewel_data or {}, c.passives.hashes or {}
	newBuild()
	build.characterLevel, build.characterLevelAutoMode = c.level or 1, false
	local tab = build.importTab
	tab.controls.charImportItemsClearSkills.state, tab.controls.charImportItemsClearItems.state = true, true
	importChar(c)
	build.characterLevel = c.level or build.characterLevel
	build.buildFlag = true
	runCallback("OnFrame")
	currentLoaded, ownConfig = true, copyTable(build.configTab.input)
	sync()
	return snapshot()
end
function A.skill(name) wantedSkill = name ~= "" and name or nil; sync(); return snapshot() end
function A.penalty(v) penalty = tonumber(v); sync(); return snapshot() end
function A.config(v) useGoalConfig = v == "1"; sync(); return snapshot() end
local function usePart(k, i)
	local ids = k == "items" and goal.itemsTab.itemSetOrderList or k == "skills" and goal.skillsTab.skillSetOrderList or k == "config" and goal.configTab.configSetOrderList
	if k == "tree" then if goal.treeTab.specList[i] and goal.treeTab.activeSpec ~= i then goal.treeTab:SetActiveSpec(i, true) end return end
	local id = ids and ids[i]
	if not id then return end
	if k == "items" then goal.itemsTab:SetActiveItemSet(id, true) elseif k == "skills" then goal.skillsTab:SetActiveSkillSet(id, true) else goal.configTab:SetActiveConfigSet(id, false, true) end
end
-- Elegir una etapa mueve juntos árbol, equipo, gemas y configuración: por nombre, por enlace {1} o, si coinciden en cantidad, por orden
function A.loadout(v)
	local parts = stageParts()
	local from, kind = mainPart(parts)
	local i = tonumber(v)
	if not goal or not from.list[i] then return snapshot() end
	local function key(s) return (s:gsub("{[%w,]+}", ""):lower():gsub("[%s%p]+", " "):gsub("^ ", ""):gsub(" $", "")) end
	local function links(s) local r = {} for id in (s:match("{([%w,]+)}") or ""):gmatch("[^,]+") do r[id] = true end return r end
	usePart(kind, i)
	for _, k in ipairs({ "tree", "items", "skills", "config" }) do
		local list, hit = parts[k].list, nil
		if k ~= kind and #list > 1 then
			for n, s in ipairs(list) do if s == from.list[i] then hit = hit or n end end
			if not hit then for n, s in ipairs(list) do for id in pairs(links(s)) do if links(from.list[i])[id] then hit = hit or n end end end end
			if not hit then for n, s in ipairs(list) do if key(s) ~= "" and key(s) == key(from.list[i]) then hit = hit or n end end end
			if not hit and #list == #from.list then hit = i end
			if hit then usePart(k, hit) end
		end
	end
	wantedSkill = nil
	rebuild(goal)
	sync()
	return snapshot()
end
-- "árbol,equipo,gemas,configuración": elige cada parte por separado
function A.stage(v)
	if not goal then return snapshot() end
	local k = 0
	for n in tostring(v):gmatch("%d+") do k = k + 1 usePart(({ "tree", "items", "skills", "config" })[k] or "", tonumber(n)) end
	wantedSkill = nil
	rebuild(goal)
	sync()
	return snapshot()
end
function A.snapshot() return snapshot() end
function A.clearGoal() goal, wantedSkill = nil, nil; sync(); return snapshot() end
function A.clearCurrent() currentLoaded, ownConfig, wantedSkill = nil, nil, nil; sync(); return snapshot() end

---------------------------------------------------------------- daño por habilidad, sets de armas y Squire
-- Calcula una habilidad sin cambiar la elegida en la app
local function run(b, gi, si, set, extra)
	local calcs, group = b.calcsTab.calcs, b.skillsTab.socketGroupList[gi]
	local old = group and group.mainActiveSkill
	if group and si then group.mainActiveSkill = si end
	wipeGlobalCache()
	local ok, env = pcall(function()
		local override = { mainSocketGroup = gi, weaponSet = set }
		for k, v in pairs(extra or {}) do override[k] = v end
		local env = calcs.initEnv(b, "CALCULATOR", override)
		env.triggerSourceCache = {}
		calcs.perform(env)
		return env
	end)
	if group then group.mainActiveSkill = old end
	wipeGlobalCache()
	if not ok then return nil, env end
	return env
end
local function skillNumbers(o)
	if not o then return nil end
	local own = (o.CombinedDPS or 0) > 0 or (o.TotalDPS or 0) > 0 or (o.AverageDamage or 0) > 0
	local m = not own and o.Minion or o
	return { hit = num(m.AverageDamage or 0), speed = num(m.HitSpeed or m.Speed or 0), dps = num((m.CombinedDPS or 0) > 0 and m.CombinedDPS or m.TotalDPS or 0), crit = num(m.CritChance or 0), minion = m ~= o }
end
local function usesSet(b, group, n) return group["set" .. n] ~= false end
local function setLabel(b, group)
	local list = {}
	for n = 1, b.itemsTab:GetWeaponSetCount() do if usesSet(b, group, n) then list[#list + 1] = n end end
	return #list == 1 and "Set " .. list[1] or "Todos los sets"
end
local function groupMain(group)
	for _, gem in ipairs(group.gemList or {}) do
		local ge = gem.grantedEffect or (gem.gemData and gem.gemData.grantedEffect)
		if not (ge and ge.support) then local n = clean(ge and ge.name or gem.nameSpec) if n ~= "" then return n end end
	end
	return ""
end
function A.skills()
	local rows, by = {}, {}
	for _, side in ipairs({ { "goal", goal or false }, { "cur", currentLoaded and build or false } }) do
		local b = side[2]
		for _, e in ipairs(b and skillEntries(b) or {}) do
			if e.enabled and not (by[e.name] and by[e.name][side[1]]) then
				local env = run(b, e.group, e.index)
				local n = env and skillNumbers(env.player.output)
				if n then
					local group = b.skillsTab.socketGroupList[e.group]
					n.set = setLabel(b, group)
					if not by[e.name] then by[e.name] = { name = e.name, group = groupMain(group) }; rows[#rows + 1] = by[e.name] end
					by[e.name][side[1]] = n
				end
			end
		end
	end
	table.sort(rows, function(x, y)
		local function v(r) return math.max(r.cur and r.cur.dps or 0, r.goal and r.goal.dps or 0) end
		if v(x) ~= v(y) then return v(x) > v(y) end
		return x.name < y.name
	end)
	return { list = rows }
end

local function setsOf(b)
	if not b then return nil end
	local res, outs = { sets = {} }, {}
	local main = b.mainSocketGroup
	local count = b.itemsTab:GetWeaponSetCount()
	for n = 1, count do
		local names, first = {}, nil
		for gi, group in ipairs(b.skillsTab.socketGroupList) do
			if group.enabled ~= false and usesSet(b, group, n) then
				first = first or gi
				for si, skill in ipairs(group.displaySkillList or {}) do
					local ge = skill.activeEffect and skill.activeEffect.grantedEffect
					if ge and ge.name then
						local env = run(b, gi, si, n)
						local v = env and skillNumbers(env.player.output) or {}
						names[#names + 1] = { name = ge.name, icon = ge.icon, only = setLabel(b, group) ~= "Todos los sets", hit = v.hit, dps = v.dps }
					end
				end
			end
		end
		local g = b.skillsTab.socketGroupList[main]
		local same = g and usesSet(b, g, n)
		local env = run(b, same and main or first or main, nil, n)
		outs[n] = env and { out = env.player.output, flags = flagsOf(env.player), same = same } or nil
		local suffix = n == 1 and "" or n == 2 and " Swap" or " Set 3"
		local points, nodes = 0, {}
		for _, node in pairs(b.spec.allocNodes) do if node.allocMode == n then points = points + 1; nodes[#nodes + 1] = node end end
		table.sort(names, function(x, y) if (x.dps or 0) ~= (y.dps or 0) then return (x.dps or 0) > (y.dps or 0) end return x.name < y.name end)
		res.sets[n] = { n = n, main = itemInfo(slotItem(b, "Weapon 1" .. suffix)), off = itemInfo(slotItem(b, "Weapon 2" .. suffix)), mainSlot = "Weapon 1" .. suffix, offSlot = "Weapon 2" .. suffix, skills = names, points = points, stats = nodeStats(nodes), active = b.itemsTab.activeItemSet.weaponSet == n }
	end
	res.changes = {}
	for n = 2, count do
		local x, y = outs[1], outs[n]
		if x and y then
			local both, rows = x.same and y.same, {}
			for _, r in ipairs(statRows(x.out, x.flags, y.out, y.flags, true)) do
				if both or (r.cat ~= "Daño" and r.cat ~= "Costos" and r.cat ~= "Esbirros") then rows[#rows + 1] = r end
			end
			res.changes[#res.changes + 1] = { from = 1, to = n, rows = rows, damage = both and mainSkillName(b) or nil }
		end
	end
	local first = res.changes[1]
	if first then res.rows, res.damage = first.rows, first.damage end
	return res
end
function A.sets() return { cur = setsOf(currentLoaded and build or nil), goal = setsOf(goal) } end

local SQUIRE = "SquireCompanionPlayer"
function findSquire(b)
	for gi, group in ipairs(b and b.skillsTab and b.skillsTab.socketGroupList or {}) do
		for _, gem in ipairs(group.gemList or {}) do
			if gem.skillId == SQUIRE or (gem.gemData and gem.gemData.grantedEffectId == SQUIRE) then return gi, group, gem end
		end
	end
end
local function squireOf(b)
	local gi, group, gem = findSquire(b)
	if not gi then return nil end
	local index = 1
	for si, skill in ipairs(group.displaySkillList or {}) do if skill.activeEffect.grantedEffect.id == SQUIRE then index = si end end
	local old = gem.skillMinionSkill
	local env = run(b, gi, index)
	local res = { level = nil, skills = {}, gear = {}, gems = {} }
	local minion = env and env.minion
	if minion then
		res.level = minion.level
		res.out, res.flags = minion.output, flagsOf(minion)
		local best = -1
		for k, skill in ipairs(minion.activeSkillList or {}) do
			gem.skillMinionSkill = k
			local e2 = run(b, gi, index)
			local o = e2 and e2.minion and e2.minion.output
			local v = skillNumbers(o) or {}
			v.name, v.level = skill.activeEffect.grantedEffect.name, skill.activeEffect.level
			res.skills[#res.skills + 1] = v
			if o and (v.dps or 0) > best then best, res.out, res.flags, res.skill = v.dps or 0, o, flagsOf(e2.minion), v.name end
		end
	end
	gem.skillMinionSkill = old
	local set = b.itemsTab.itemSets[gem.skillMinionItemSet or -1]
	if set and set == b.itemsTab.activeItemSet then res.shared = true end
	for _, slot in ipairs(b.itemsTab.orderedSlots) do
		local name = slot.slotName
		if set and not slot.nodeId and type(set[name]) == "table" and (set[name].selItemId or 0) ~= 0 then res.gear[name] = itemInfo(b.itemsTab.items[set[name].selItemId]) end
	end
	for _, g in ipairs(group.gemList) do
		local ge = g.grantedEffect or (g.gemData and g.gemData.grantedEffect)
		res.gems[#res.gems + 1] = { name = clean(ge and ge.name or g.nameSpec), level = g.level, quality = g.quality, support = ge and ge.support and true or false }
	end
	return res
end
function A.squire()
	local a, b = squireOf(currentLoaded and build or nil), squireOf(goal)
	if not a and not b then return { has = false } end
	local rows = statRows(a and a.out, a and a.flags or {}, b and b.out, b and b.flags or {}, false, true)
	for _, e in ipairs({ { "Armour", "Armadura" }, { "Evasion", "Evasión" }, { "BlockChance", "Prob. de bloqueo", "%" }, { "Str", "Fuerza" }, { "Dex", "Destreza" }, { "Int", "Inteligencia" } }) do
		local x, y = a and a.out and num(a.out[e[1]]), b and b.out and num(b.out[e[1]])
		if (x or 0) ~= 0 or (y or 0) ~= 0 then rows[#rows + 1] = { id = "", stat = e[1], label = e[2], cur = x, goal = y, dec = 0, suffix = e[3] or "", lower = false } end
	end
	local gear, seen, skills, by = {}, {}, {}, {}
	for _, slot in ipairs(build.itemsTab.orderedSlots) do
		local n = slot.slotName
		local x, y = a and a.gear[n], b and b.gear[n]
		if (x or y) and not seen[n] then seen[n] = true; gear[#gear + 1] = { slot = n, label = slotLabel(n), cur = x, goal = y } end
	end
	for _, side in ipairs({ { "goal", b }, { "cur", a } }) do
		for _, v in ipairs(side[2] and side[2].skills or {}) do
			if not by[v.name] then by[v.name] = { name = v.name }; skills[#skills + 1] = by[v.name] end
			by[v.name][side[1]] = v
		end
	end
	return { has = true, inCur = a ~= nil, inGoal = b ~= nil, shared = a and a.shared or false, sharedGoal = b and b.shared or false, level = a and a.level, goalLevel = b and b.level, rows = rows, resist = resistRows(a and a.out, b and b.out), gear = gear, skills = skills, gemsCur = a and a.gems or {}, gemsGoal = b and b.gems or {} }
end

-- De dónde sale un número, con el desglose de PoB
local SOURCES = {
	FireResist = { "FireResist", "ElementalResist" }, ColdResist = { "ColdResist", "ElementalResist" }, LightningResist = { "LightningResist", "ElementalResist" }, ChaosResist = { "ChaosResist" },
	Str = { "Str", "StrDex", "StrInt", "All" }, Dex = { "Dex", "StrDex", "DexInt", "All" }, Int = { "Int", "StrInt", "DexInt", "All" }, EffectiveMovementSpeedMod = { "MovementSpeed" },
}
local function breakdownOf(b, sd)
	local env = b and b.calcsTab.calcsEnv
	local actor = env and env.player
	if not actor then return { lines = {}, mods = {} } end
	local lines, mods = {}, {}
	local bd = actor.breakdown or {}
	local key = sd.breakdown and sd.breakdown ~= "" and sd.breakdown or sd.stat
	local ns, name = key:match("^(%a+)%.(%a+)$")
	local data = ns and type(bd[ns]) == "table" and bd[ns][name] or bd[key]
	if not data and type(bd.MainHand) == "table" then data = bd.MainHand[key] end
	if type(data) == "table" then
		for _, l in ipairs(data) do if type(l) == "string" then lines[#lines + 1] = clean(l) end end
		for _, s in ipairs(data.slots or {}) do lines[#lines + 1] = ("%s: %s"):format(clean(s.sourceName or s.source or "?"), clean(s.total or s.base)) end
	end
	local names = SOURCES[sd.stat] or sd.modNames
	if names and names[1] and names[1] ~= "" then
		local ok, rows = pcall(helpers.TabulateMods, { modName = names }, actor)
		if ok then
			table.sort(rows, function(x, y) return math.abs(tonumber(x.value) or 0) > math.abs(tonumber(y.value) or 0) end)
			for _, row in ipairs(rows) do
				local ok2, value, kind, source, modName = pcall(helpers.FormatModRow, row, { modName = names }, b)
				if ok2 then mods[#mods + 1] = { value = clean(value), kind = clean(kind), source = clean(source), name = clean(modName) } end
			end
		end
	end
	return { lines = lines, mods = mods }
end
function A.detail(id)
	local ms = build.minionDisplayStats[tonumber(id:match("^m(%d+)$")) or 0]
	if ms then return { label = ES[ms.stat] or ms.label, cur = { lines = {}, mods = {} }, goal = { lines = {}, mods = {} } } end
	local sd = build.displayStats[tonumber(id) or 0]
	if not sd then for _, s in ipairs(build.displayStats) do if s.stat == id then sd = s break end end end
	if not sd then return { cur = { lines = {}, mods = {} }, goal = { lines = {}, mods = {} } } end
	return { label = ES[sd.stat] or sd.label, cur = breakdownOf(currentLoaded and build or nil, sd), goal = breakdownOf(goal, sd) }
end

-- Compara un ítem en cada ranura posible, sobre el personaje actual
local function compareWith(override)
	local calc, base = build.calcsTab:GetMiscCalculator()
	local out = calc(override)
	local flags = flagsOf(build.calcsTab.mainEnv.player)
	return statRows(base, flags, out, flags, true), base, out
end
local function pct(a, b) if not a or a == 0 then return 0 end return ((b or 0) / a - 1) * 100 end
local function damage(o)
	local own = (o.FullDPS and o.FullDPS > 0 and o.FullDPS) or o.CombinedDPS or o.TotalDPS or 0
	local m = o.Minion
	return own > 0 and own or m and (m.CombinedDPS or m.TotalDPS) or 0
end
local function effect(base, out)
	local miss = 0
	for _, e in ipairs({ "Fire", "Cold", "Lightning" }) do miss = miss + (base["Missing" .. e .. "Resist"] or 0) - (out["Missing" .. e .. "Resist"] or 0) end
	return { dps = num(pct(damage(base), damage(out))), ehp = num(pct(base.TotalEHP, out.TotalEHP)), res = num(miss) }
end
-- Las armas se prueban en su propio set: PoB elige el set según la habilidad y, si usa el otro, no cambiaría nada
local function weaponRow(slot, item, force)
	local set, rows, main, skills = slot.weaponSet, {}, build.mainSocketGroup, {}
	local extra = { repSlotName = slot.slotName, repItem = item }
	local chosen
	for _, e in ipairs(skillEntries(build)) do
		local group = build.skillsTab.socketGroupList[e.group]
		if e.enabled and (force or usesSet(build, group, set)) then
			local isMain = e.group == main and e.index == (group.mainActiveSkill or 1)
			local x, y = run(build, e.group, e.index, set), run(build, e.group, e.index, set, extra)
			if x and y then
				local p, q = skillNumbers(x.player.output), skillNumbers(y.player.output)
				if p.dps ~= 0 or q.dps ~= 0 or p.hit ~= 0 or q.hit ~= 0 then skills[#skills + 1] = { name = e.name, cur = p, goal = q, main = isMain } end
				if isMain or not chosen or (not chosen.main and p.dps > chosen.dps) then chosen = { main = isMain, dps = p.dps, x = x, y = y, name = e.name } end
			end
		end
	end
	if not chosen then return nil end
	local x, y = chosen.x.player, chosen.y.player
	local flags = flagsOf(x)
	table.sort(skills, function(a, b) local m, n = math.max(a.cur.dps, a.goal.dps), math.max(b.cur.dps, b.goal.dps) if m ~= n then return m > n end return a.name < b.name end)
	return { skill = chosen.name, other = not chosen.main, skills = skills, rows = statRows(x.output, flags, y.output, flagsOf(y), true), effect = effect(x.output, y.output) }
end
local copied
-- Ficha completa de un ítem o una gema, con las líneas que arma PoB (mismos colores y orden que en el juego)
function A.tip(json)
	local p = dkjson.decode(json) or {}
	local b = p.side == "goal" and goal or p.side ~= "goal" and currentLoaded and build
	local tp = new("Tooltip"):Tooltip()
	if p.g then
		local group = b and b.skillsTab.socketGroupList[p.g]
		local gem = group and group.gemList[p.i]
		if not gem then error("Esa gema ya no está") end
		local ge = gem.grantedEffect or gem.gemData and gem.gemData.grantedEffect
		local known = gem.gemData or ge and data.gems[data.gemForSkill[ge] or ""]
		if not known then return { lines = { { z = 22, t = "^x1BA29B" .. clean(ge and ge.name or gem.nameSpec) }, { z = 16, t = ge and (ge.description or "Esta habilidad viene de un ítem") or "PoB no conoce esta gema" } } } end
		local inst = setmetatable({ gemData = known }, { __index = gem })
		-- Si falta algún texto de PoB (pasa cuando la carpeta de la app tiene una ruta larguísima), se muestra lo que llegó a armar
		local ok, err = pcall(LoadModule("Classes/GemTooltip").AddGemTooltip, tp, b, inst)
		if not ok and #tp.lines == 0 then error(err, 0) end
	else
		local item = p.side == "item" and copied or b and b.itemsTab.items[p.item]
		if not item then error("Ese ítem ya no está") end
		b = b or build
		local tab = b.itemsTab
		local old = tab.showStatDifferences
		tab.showStatDifferences = false
		local ok, err = pcall(function() tab:AddItemTooltip(tp, item, p.slot and tab.slots[p.slot] or nil) end)
		tab.showStatDifferences = old
		if not ok then error(err, 0) end
	end
	local lines = {}
	for _, l in ipairs(tp.lines) do
		if l.text then
			if l.text:find("Tip: ", 1, true) then break end
			lines[#lines + 1] = { z = l.size, t = l.text }
		elseif #lines > 0 and lines[#lines].t then lines[#lines + 1] = { sep = true } end
	end
	if #lines > 0 and lines[#lines].sep then lines[#lines] = nil end
	return { lines = lines }
end
function A.item(text)
	if not currentLoaded then error("Primero carga tu personaje") end
	if text:find("Clase de objeto", 1, true) or text:find("Rareza:", 1, true) then error("El ítem está en español. PoB solo entiende ítems copiados con el juego en inglés") end
	if not text:find("Rarity:", 1, true) then error("Lo copiado no parece un ítem. Pon el cursor sobre un ítem y presiona Ctrl+C") end
	text = text:gsub("\r", "")
	-- El juego agrega este aviso antes del nombre y PoB lo tomaría como nombre
	local cut
	text, cut = text:gsub("You cannot use this item[^\n]*\n%-*\n?", "")
	local ok, item = pcall(function() return new("Item"):Item(text) end)
	if not ok or not item.base then error("PoB no reconoce este ítem") end
	pcall(function() item:NormaliseQuality() end)
	item:BuildModList()
	local slots, sets = {}, build.itemsTab:GetWeaponSetCount()
	for _, slot in ipairs(build.itemsTab.orderedSlots) do
		local set = slot.weaponSet
		if set and set <= sets then
			if build.itemsTab:IsItemValidForSlot(item, slot.slotName) then
				local ok2, r = pcall(weaponRow, slot, item)
				if ok2 and not r and slotItem(build, slot.slotName) == nil and #slots > 0 then ok2 = false end
				if ok2 and not r then ok2, r = pcall(weaponRow, slot, item, true) if ok2 and r then r.unused = true end end
				if ok2 and r then r.slot, r.label, r.cur = slot.slotName, slotLabel(slot.slotName), itemInfo(slotItem(build, slot.slotName)); slots[#slots + 1] = r end
			end
		elseif not set and slot:IsShown() and not slot.inactive and (not slot.nodeId or build.spec.allocNodes[slot.nodeId]) and build.itemsTab:IsItemValidForSlot(item, slot.slotName) then
			local ok2, rows, base, out = pcall(compareWith, { repSlotName = slot.slotName, repItem = item })
			if ok2 then slots[#slots + 1] = { slot = slot.slotName, label = slot.nodeId and "Joya del árbol" or slotLabel(slot.slotName), cur = itemInfo(slotItem(build, slot.slotName)), rows = rows, effect = effect(base, out) } end
		end
	end
	if #slots == 0 then error("Tu personaje no tiene una ranura para este ítem") end
	copied = item
	return { item = itemInfo(item), slots = slots, unusable = cut > 0 }
end

-- Qué cambio de la meta te ayuda más: se prueba cada uno sobre tu personaje
function A.upgrades()
	if not currentLoaded or not goal then error("Carga tu personaje y la build a seguir") end
	local list = {}
	local calc, base = build.calcsTab:GetMiscCalculator()
	for _, slot in ipairs(build.itemsTab.orderedSlots) do
		local want = not slot.nodeId and slotItem(goal, slot.slotName)
		if want then
			local have = slotItem(build, slot.slotName)
			if not have or have:BuildRaw() ~= want:BuildRaw() then
				local ok, out = pcall(function()
					local copy = new("Item"):Item(want:BuildRaw()); copy:BuildModList()
					return calc({ repSlotName = slot.slotName, repItem = copy })
				end)
				if ok then local e = effect(base, out); list[#list + 1] = { kind = "Equipo", slot = slot.slotName, label = slotLabel(slot.slotName), item = itemInfo(want, goal, slot.slotName), name = slotLabel(slot.slotName) .. ": " .. clean(want.title or want.name), dps = e.dps, ehp = e.ehp, res = e.res } end
			end
		end
	end
	for id, n in pairs(goal.spec.allocNodes) do
		if (n.type == "Notable" or n.type == "Keystone") and not build.spec.allocNodes[id] and build.spec.nodes[id] then
			local ok, out = pcall(calc, { addNodes = { [build.spec.nodes[id]] = true } })
			if ok then local e = effect(base, out); list[#list + 1] = { kind = "Pasiva", node = nodeInfo(n), name = clean(n.dn), dps = e.dps, ehp = e.ehp, res = e.res } end
		end
	end
	table.sort(list, function(x, y)
		local sx, sy = (x.dps or 0) + (x.ehp or 0), (y.dps or 0) + (y.ehp or 0)
		if sx ~= sy then return sx > sy end
		return x.name < y.name
	end)
	return { list = list }
end

---------------------------------------------------------------- árbol de pasivas
local trial = {} -- árbol de antes de probar cambios, por lado
local function sideBuild(side)
	if side == "goal" then return goal end
	return currentLoaded and build or nil
end
---------------------------------------------------------------- factores
-- Todo lo que influye en un número: los modificadores que PoB suma y, medido de verdad, cuánto cambia el número al quitar cada pasiva, ítem o gema.
local calcSections
local HIT, NAMES_HIT_TAKEN = { "HitDamage", "Crit", "HitChance" }, { "Life", "EnergyShield", "Ward", "DamageTaken", "ElementalDamageTaken", "DamageTakenWhenHit", "ElementalResist" }
local function factorSpec(sd)
	local st = sd.stat
	local function names(...) return { names = { ... } } end
	if SOURCES[st] then return { names = SOURCES[st] } end
	local secs
	if st:match("Ignite") or st:match("BurningGround") then secs = { "HitDamage", "Crit", "Ignite" }
	elseif st:match("Bleed") then secs = { "HitDamage", "Crit", "Bleed" }
	elseif st:match("Poison") or st:match("Caustic") then secs = { "HitDamage", "Crit", "Poison" }
	elseif st == "TotalDot" or st == "WithDotDPS" or st == "TotalDotDPS" then secs = { "Dot", "HitDamage" }
	elseif st:match("^Average") or st == "TotalDPS" or st:match("^Combined") or st == "FullDPS" or st == "CullingDPS" or st:match("^Impale") then secs = { unpack(HIT) } end
	if secs then
		if st:match("DPS") and not st:match("^IgniteDPS") then secs[#secs + 1] = "Speed" end
		return { sections = secs, gem = true }
	end
	if st == "Speed" or st == "HitSpeed" or st == "FiringRate" or st == "ReloadTime" then return { sections = { "Speed" } } end
	if st:match("CritChance") then return { sections = { "Crit" }, only = "CritChance" } end
	if st == "CritMultiplier" then return { sections = { "Crit" }, only = "CritMultiplier" } end
	if st:match("HitChance") then return { sections = { "HitChance" } } end
	local res = st:match("^(%a+)ResistOverCap$")
	if res then return { names = SOURCES[res .. "Resist"] } end
	local hit = st:match("^(%a+)MaximumHitTaken$")
	if hit or st == "TotalEHP" then
		local l = { unpack(NAMES_HIT_TAKEN) }
		for _, e in ipairs(hit and { hit } or { "Fire", "Cold", "Lightning", "Chaos", "Physical" }) do l[#l + 1] = e .. "Resist" l[#l + 1] = e .. "ResistMax" l[#l + 1] = e .. "DamageTaken" end
		if not hit or hit == "Physical" then l[#l + 1] = "Armour" l[#l + 1] = "PhysicalDamageReduction" l[#l + 1] = "ArmourAndEvasion" l[#l + 1] = "Defences" end
		if not hit then for _, n in ipairs({ "Evasion", "BlockChance", "SpellBlockChance", "SpellSuppressionChance", "DeflectionRating" }) do l[#l + 1] = n end end
		return { names = l }
	end
	local pool, kind = st:match("^Spec:(%a+)Inc$"), nil
	if pool then return { names = { pool, "Defences" }, modType = "INC", tree = true } end
	pool, kind = st:match("^(%a-)(Regen)"), nil
	if pool == "Life" or pool == "Mana" or pool == "EnergyShield" or pool == "Ward" or pool == "Rage" then return names(pool .. "Regen", pool .. "RegenPercent", pool .. "Degen", pool .. "DegenPercent", pool .. "RecoveryRate", pool) end
	pool = st:match("^Net(%a+)Regen$") if pool then return names(pool .. "Regen", pool .. "RegenPercent", pool .. "Degen", pool .. "RecoveryRate") end
	pool = st:match("^(%a+)Leech") if pool then return { sections = { "LeechGain" }, only = "^" .. pool } end
	pool = st:match("^(%a+)Unreserved") or st:match("^Reserved(%a+)") if pool then return names(pool, pool .. "Reserved", pool .. "ReservationEfficiency", "ReservationEfficiency", "Reserved") end
	if st:match("BlockChance") then return names("BlockChance", "SpellBlockChance", "BlockChanceMax") end
	if st:match("EvadeChance") then return names("Evasion", "ArmourAndEvasion", "Defences", "EvadeChance") end
	if st == "PhysicalDamageReduction" then return names("Armour", "ArmourAndEvasion", "Defences", "PhysicalDamageReduction") end
	if st:match("Cost$") then return { names = { "Cost", "CostNoMult", st, st:gsub("PerSecond", ""):gsub("Percent", ""), "SupportManaMultiplier" }, cfg = "skill" } end
	if st:match("^MovementSpeed") then return names("MovementSpeed", "MovementSpeedPenalty") end
	if st:match("Duration") then return { names = { "Duration", "SkillAndDamagingAilmentDuration", "PrimaryDuration", "SecondaryDuration" }, cfg = "skill" } end
	if sd.modNames and sd.modNames[1] and sd.modNames[1] ~= "" then return { names = sd.modNames, cfg = st:match("^Area") and "skill" or nil } end
	return { names = { st }, cfg = category(st) == "Daño" and "skill" or nil }
end
-- Los mismos cuadros que la pestaña Calcs de PoB, sin los que no aplican a la habilidad
local function eachCell(b, actor, player, ids, fn)
	calcSections = calcSections or LoadModule("Modules/CalcSections")
	local tab, want = b.calcsTab, {}
	for _, id in ipairs(ids) do want[id] = true end
	for _, section in ipairs(calcSections) do
		if want[section[2]] then
			for _, sub in ipairs(section[5]) do
				if tab:CheckFlag(sub.data, actor, player) then
					for _, row in ipairs(sub.data) do
						if tab:CheckFlag(row, actor, player) then
							for _, col in ipairs(row) do for _, cell in ipairs(col) do if cell.modName and tab:CheckFlag(cell, actor, player) then fn(cell) end end end
						end
					end
				end
			end
		end
	end
end
local function factorMods(b, sd)
	local env = b.calcsTab.calcsEnv
	local actor = env and env.player
	if not actor or not actor.mainSkill then return {} end
	local spec, seen, list = factorSpec(sd), {}, {}
	local function add(cell)
		local ok, rows = pcall(helpers.TabulateMods, cell, actor)
		for _, row in ipairs(ok and rows or {}) do
			local m = row.mod
			if m and not seen[m] and row.value and row.value ~= 0 and not (spec.tree and not (m.source or ""):match("^Tree")) then
				seen[m] = true
				list[#list + 1] = { mod = m, value = row.value, enemy = cell.enemy }
			end
		end
	end
	if spec.sections then
		eachCell(b, actor, env.player, spec.sections, function(cell)
			local first = type(cell.modName) == "table" and cell.modName[1] or cell.modName
			if not spec.only or first:match(spec.only) then add(cell) end
		end)
		if spec.gem then add({ modName = { "GemLevel", "GemSupportLevel" }, cfg = "skill" }) end
	else
		add({ modName = spec.names, modType = spec.modType, cfg = spec.cfg })
	end
	return list
end
-- La línea del ítem o de la pasiva de donde sale un modificador, tal como se lee en el juego
local function sameMod(x, m, strict) return x.name == m.name and x.type == m.type and (not strict or x.value == m.value) end
local function findLine(lines, m)
	for _, strict in ipairs({ true, false }) do
		for _, l in ipairs(lines) do for _, x in ipairs(l.mods or {}) do if x == m or sameMod(x, m, strict) then return l.text end end end
	end
end
local function itemLines(item)
	local r = {}
	for _, listName in ipairs({ "enchantModLines", "runeModLines", "implicitModLines", "explicitModLines" }) do
		for _, line in ipairs(item[listName] or {}) do
			local ok, shown = pcall(function() return item:CheckModLineVariant(line) end)
			if not ok or shown then r[#r + 1] = { text = clean(itemLib.formatModLine and itemLib.formatModLine(line) or line.line), mods = line.modList } end
		end
	end
	return r
end
local function nodeLines(node)
	local r = {}
	for i, text in ipairs(node.sd or {}) do r[#r + 1] = { text = clean(text), mods = node.mods and node.mods[i] and node.mods[i].list } end
	return r
end
local function gemEffect(gem) return gem.gemData and gem.gemData.grantedEffect or gem.grantedEffect end

-- Qué se puede quitar para medir
local function sourcesOf(b)
	local list = {}
	for id, node in pairs(b.spec.allocNodes) do
		if node.type ~= "ClassStart" and node.type ~= "AscendClassStart" and node.sd and #node.sd > 0 then
			list[#list + 1] = { key = "tree:" .. id, group = "Árbol", node = node, name = clean(node.dn), sub = node.ascendancyName or node.isQuestReward and "Recompensa de campaña" or node.type == "Keystone" and "Piedra angular" or node.type == "Notable" and "Notable" or (node.allocMode or 0) > 0 and "Set " .. node.allocMode or "", order = node.type == "Notable" and 1 or node.type == "Keystone" and 0 or 2 }
		end
	end
	for _, slot in ipairs(b.itemsTab.orderedSlots) do
		if not slot.nodeId then
			local item = slotItem(b, slot.slotName)
			if item then list[#list + 1] = { key = "item:" .. slot.slotName, group = "Equipo", slot = slot.slotName, item = item, name = clean(item.title or item.name), sub = slotLabel(slot.slotName), rarity = item.rarity, order = 0 } end
		end
	end
	for name, slot in pairs(b.itemsTab.slots) do
		local item = slot.nodeId and b.spec.allocNodes[slot.nodeId] and slotItem(b, name)
		if item then list[#list + 1] = { key = "item:" .. name, group = "Joyas", slot = name, item = item, name = clean(item.title or item.name), sub = clean(item.baseName), rarity = item.rarity, order = 0 } end
	end
	for gi, group in ipairs(b.skillsTab.socketGroupList) do
		if not group.source and (group.enabled ~= false or gi == b.mainSocketGroup) then
			for i, gem in ipairs(group.gemList or {}) do
				local ge = gemEffect(gem)
				if ge and gem.enabled ~= false and (ge.support or gi ~= b.mainSocketGroup) then
					list[#list + 1] = { key = "gem:" .. gi .. ":" .. i, group = "Gemas", gem = gem, skill = ge.id, name = clean(ge.name), sub = ge.support and "Soporte de " .. groupMain(group) or "Habilidad", order = gi == b.mainSocketGroup and 0 or 1 }
				end
			end
		end
	end
	table.sort(list, function(x, y) if x.order ~= y.order then return x.order < y.order end return x.key < y.key end)
	return list
end
local function keep(out)
	if not out then return {} end
	local r = {}
	for _, sd in ipairs(build.displayStats) do if sd.stat then local v = out[sd.stat] if type(v) == "table" and sd.childStat then r[sd.stat] = r[sd.stat] or {} r[sd.stat][sd.childStat] = v[sd.childStat] elseif type(v) == "number" then r[sd.stat] = v end end end
	if type(out.Minion) == "table" then r.Minion = {} for _, sd in ipairs(build.minionDisplayStats) do if sd.stat and type(out.Minion[sd.stat]) == "number" then r.Minion[sd.stat] = out.Minion[sd.stat] end end end
	return r
end
local measured = {}
local function measureState(b, side)
	local m = measured[side]
	if m and m.b == b and m.rev == b.outputRevision and m.spec == b.spec and m.group == b.mainSocketGroup then return m end
	m = { b = b, rev = b.outputRevision, spec = b.spec, group = b.mainSocketGroup, at = 0, list = sourcesOf(b), outs = {} }
	local env = run(b, b.mainSocketGroup)
	m.base = env and keep(env.player.output)
	measured[side] = m
	return m
end
-- Mide de a poco, para que la ventana siga respondiendo
function A.measure(json)
	local p = dkjson.decode(json) or {}
	local b = sideBuild(p.side)
	if not b then return { done = 0, total = 0 } end
	local limit = os.clock() + (p.ms or 250) / 1000
	local m = measureState(b, p.side)
	if not m.base then return { done = 0, total = 0 } end
	while m.at < #m.list do
		local s = m.list[m.at + 1]
		local gem, was = s.gem, s.gem and s.gem.enabled
		if gem then gem.enabled = false end
		local env = run(b, m.group, nil, nil, s.node and { removeNodes = { [s.node] = true } } or s.slot and { repSlotName = s.slot } or nil)
		if gem then gem.enabled = was end
		m.outs[s.key] = env and keep(env.player.output) or false
		m.at = m.at + 1
		if os.clock() > limit then break end
	end
	return { done = m.at, total = #m.list }
end
local OTHER = { Base = "Base de la clase y el nivel", Config = "Configuración", Quest = "Campaña", Strength = "Tu Fuerza", Dexterity = "Tu Destreza", Intelligence = "Tu Inteligencia", ["Strength requirement"] = "Requisito", Penalty = "Penalización", ["Resistance Penalty"] = "Penalización de campaña" }
local function statById(id)
	local mi = tonumber(tostring(id):match("^m(%d+)$"))
	if mi then return build.minionDisplayStats[mi], true end
	local sd = build.displayStats[tonumber(id) or 0]
	if not sd then for _, s in ipairs(build.displayStats) do if s.stat == id then sd = s break end end end
	return sd, false
end
function A.factors(json)
	local p = dkjson.decode(json) or {}
	local b, sd, minion = sideBuild(p.side), statById(p.id)
	if not b or not sd then return { rows = {}, done = 0, total = 0 } end
	local m = measured[p.side]
	if not (m and m.b == b and m.rev == b.outputRevision and m.spec == b.spec and m.group == b.mainSocketGroup) then m = nil end
	local list = m and m.list or sourcesOf(b)
	local rival = sideBuild(p.side == "goal" and "cur" or "goal")
	local by, bySkill, byItem, rows = {}, {}, {}, {}
	for _, s in ipairs(list) do
		local r = { key = s.key, group = s.group, name = s.name, sub = s.sub, rarity = s.rarity, lines = {}, node = s.node and s.node.id, only = s.node and rival and not rival.spec.allocNodes[s.node.id] or nil }
		by[s.key] = { r = r, s = s, all = s.node and nodeLines(s.node) or s.item and itemLines(s.item) or {} }
		if s.skill and not bySkill[s.skill] then bySkill[s.skill] = by[s.key] end
		if s.item then for id, it in pairs(b.itemsTab.items) do if it == s.item and not byItem[id] then byItem[id] = by[s.key] end end end
		rows[#rows + 1] = by[s.key]
	end
	local function put(e, text) if not e.has then e.has = {} end if not e.has[text] then e.has[text] = true e.r.lines[#e.r.lines + 1] = text end end
	for _, f in ipairs(minion and {} or factorMods(b, sd)) do
		local src = f.mod.source or ""
		local kind = src:match("^[^:]+") or "?"
		local e = kind == "Tree" and by["tree:" .. (src:match("Tree:(%d+)") or "")] or kind == "Item" and (f.mod.sourceSlot and by["item:" .. tostring(f.mod.sourceSlot)] or byItem[tonumber(src:match("Item:(%-?%d+)"))]) or kind == "Skill" and bySkill[src:match("Skill:(.+)")]
		local value = type(f.value) == "number" and math.floor(f.value * 100 + 0.5) / 100 or f.value
		local own = clean(helpers.FormatCalcModValue(value, f.mod.type)) .. " " .. clean(helpers.FormatCalcModName(f.mod.name))
		if e then put(e, findLine(e.all, f.mod) or own)
		else
			local name = clean(helpers.ResolveSourceName(f.mod, b))
			if name == "" then name = f.mod.name == "GemLevel" and "Nivel de la gema" or OTHER[kind] or (src:match(":(.+)") or kind) end
			if kind == "Base" and f.mod.name:find("Resist") and type(f.value) == "number" and f.value < 0 then name = "Penalización de campaña" end
			local group = f.enemy and "Enemigo" or (kind == "Tree" and "Árbol" or kind == "Item" and "Equipo" or kind == "Skill" and "Gemas" or "Otros")
			local key = "x:" .. group .. ":" .. name
			if not by[key] then by[key] = { r = { key = key, group = group, name = name, sub = kind == "Skill" and "Habilidad" or "", lines = {}, fixed = true }, all = {} } rows[#rows + 1] = by[key] end
			put(by[key], own)
		end
	end
	local base = m and m.base and scaled(sd, valueOf(minion and m.base.Minion or m.base, sd)) or nil
	local out = {}
	for _, e in ipairs(rows) do
		local r, o = e.r, m and m.outs[e.r.key]
		if o and base then
			local without = scaled(sd, valueOf(minion and o.Minion or o, sd)) or 0
			local d = base - without
			if math.abs(d) <= math.max(1e-7, math.abs(base) * 1e-9) then d = 0 end
			r.impact = num(d)
			r.pct = without ~= 0 and d ~= 0 and num(d / math.abs(without) * 100) or nil
			if d ~= 0 and #r.lines == 0 then for _, l in ipairs(e.all) do r.lines[#r.lines + 1] = l.text end r.whole = true end
		end
		if #r.lines > 0 or (r.impact or 0) ~= 0 then out[#out + 1] = r end
	end
	table.sort(out, function(x, y)
		local a, c = math.abs(x.impact or 0), math.abs(y.impact or 0)
		if a ~= c then return a > c end
		return x.key < y.key
	end)
	local dec, suffix = parseFmt(sd.fmt)
	return { label = LABEL_ES[sd.label] or ES[sd.stat] or sd.label, rows = out, done = m and m.at or 0, total = #list, value = base, dec = dec, suffix = suffix, lower = sd.lowerIsBetter or false }
end
local function treeText(list) local r = {} for _, s in ipairs(list or {}) do r[#r + 1] = clean(s) end return r end
-- Lo que no cambia entre personajes: posiciones, caminos y textos
function A.treeData()
	local b = currentLoaded and build or goal
	if not b then return { nodes = {} } end
	local tree, nodes, lines, groups, seen = b.spec.tree, {}, {}, {}, {}
	for id, n in pairs(tree.nodes) do
		if n.x and n.group and not n.isProxy and not n.group.isProxy and n.type ~= "OnlyImage" and n.type ~= "ClassStart" then
			local opts
			if n.isAttribute or n.isMultipleChoiceVariant then opts = {} for i, o in ipairs(n.options) do opts[i] = { n = clean(o.dn), s = treeText(o.sd) } end end
			local size = n.targetSize or {}
			local over = size.overlay or size
			nodes[#nodes + 1] = { id = id, x = num(n.x), y = num(n.y), t = n.type, i = n.type ~= "Socket" and n.icon or nil, f = n.overlay and n.overlay.alloc, u = n.overlay and n.overlay.unalloc, r = size.width or 0, o = over.width or 0, n = clean(n.dn), s = n.isMultipleChoiceVariant and treeText(n.stats) or treeText(n.sd), a = n.ascendancyName, q = n.isQuestReward or nil, w = n.isOnlyWeaponSet or nil, j = n.containJewelSocket or nil, opts = opts }
		end
	end
	for _, c in ipairs(tree.connectors) do
		local key = c.nodeId1 .. "-" .. c.nodeId2
		if not seen[key] then
			seen[key] = true
			local orbit = c.type:match("^Orbit(%d+)$")
			local v = orbit and c.vert.Normal
			lines[#lines + 1] = v and { c.nodeId1, c.nodeId2, num(v[1]), num(v[2]), num(tree.orbitRadii[tonumber(orbit) + 1] * tree.scaleImage) } or { c.nodeId1, c.nodeId2 }
		end
	end
	for _, g in pairs(tree.groups) do if g.background and not g.isProxy then groups[#groups + 1] = { x = num(g.x + (g.background.offsetX or 0)), y = num(g.y + (g.background.offsetY or 0)), i = g.background.image, h = g.background.isHalfImage and true or nil } end end
	local asc = {}
	for name, d in pairs(tree.ascendNameMap) do local a = d.ascendClass if a.background then asc[#asc + 1] = { id = name, n = clean(a.name), x = a.background.x, y = a.background.y, r = a.background.width, by = a.replaceBy, of = a.replace } end end
	return { version = b.spec.treeVersion, nodes = nodes, lines = lines, groups = groups, asc = asc }
end
local function treeSide(side)
	local b = sideBuild(side)
	if not b then return nil end
	local spec, base = b.spec, b.spec.tree.nodes
	local res = { alloc = {}, over = {}, hidden = {}, jewels = {}, sets = b.itemsTab:GetWeaponSetCount(), class = clean(spec.curClassName), asc = spec.curAscendClassBaseName, version = spec.treeVersion }
	for id, n in pairs(spec.allocNodes) do if n.type ~= "ClassStart" then res.alloc[#res.alloc + 1] = { id, n.allocMode or 0 } end end
	for id, n in pairs(spec.nodes) do
		local t = base[id]
		if t and n.x then
			local same = t.dn == n.dn and #(t.sd or {}) == #(n.sd or {})
			for i, l in ipairs(same and n.sd or {}) do if l ~= t.sd[i] then same = false end end
			if not same and (n.alloc or not n.isMultipleChoiceVariant) then res.over[#res.over + 1] = { id = id, n = clean(n.dn), s = treeText(n.sd), i = n.icon ~= t.icon and n.icon or nil } end
			local hide = n.variantRequirement and not spec:IsNodeVariantVisible(n)
			for _, need in ipairs(n.unlockConstraint and n.unlockConstraint.nodes or {}) do if not (spec.nodes[need] and spec.nodes[need].alloc) then hide = true end end
			if hide then res.hidden[#res.hidden + 1] = id end
		end
	end
	for _, slot in pairs(b.itemsTab.slots) do
		local item = slot.nodeId and slot.selItemId and slot.selItemId ~= 0 and b.itemsTab.items[slot.selItemId]
		if item then
			local info, index = itemInfo(item), spec:GetJewelRadiusIndex(item)
			local r = index and data.jewelRadius[index]
			info.id, info.key = slot.nodeId, data.itemBases[item.baseName] and item.rarity == "UNIQUE" and spec.tree.ddsMap[item.title] and item.title or item.baseName
			info.radius, info.on = r and r.outer * data.gameConstants["PassiveTreeJewelDistanceMultiplier"] or nil, spec.allocNodes[slot.nodeId] ~= nil
			res.jewels[#res.jewels + 1] = info
		end
	end
	local used, asc, _, _, w1, w2, w3 = spec:CountAllocNodes()
	res.points = { used = used, asc = asc, set1 = w1, set2 = w2, set3 = w3 }
	local start = spec.nodes[spec.curClass and spec.curClass.startNodeId]
	if start then res.x, res.y = num(start.x), num(start.y) end
	local before = trial[side]
	if before and before.spec == spec then
		local was, add, del = {}, 0, 0
		for _, id in ipairs(before.state.hashList) do was[id] = true if not spec.allocNodes[id] then del = del + 1 end end
		for id in pairs(spec.allocNodes) do if not was[id] then add = add + 1 end end
		res.trial = { add = add, del = del }
	end
	return res
end
function A.treeState() return { cur = treeSide("cur"), goal = treeSide("goal") } end

local function pathOf(b, node, mode)
	local spec, list = b.spec, {}
	if node.alloc then
		for _, n in ipairs(node.depends or {}) do list[#list + 1] = n end
	elseif node.path then
		local old = spec.allocMode
		spec.allocMode = node.ascendancyName and 0 or mode
		local path = #(node.intuitiveLeapLikesAffecting or {}) > 0 and { node } or spec:GetEffectiveAllocationPath(node) or {}
		spec.allocMode = old
		for _, n in ipairs(path) do if not n.alloc then list[#list + 1] = n end end
	end
	return list
end
local function treeArgs(json)
	local p = dkjson.decode(json) or {}
	local b = sideBuild(p.side)
	if not b then error("Primero carga tu personaje") end
	return p, b, b.spec.nodes[p.id]
end
-- Las pasivas del camino como quedarían asignadas: atributo o variante elegidos y puntos del set. Son copias, el árbol no cambia
local function asAllocated(b, list, p)
	local spec, set, attr = b.spec, {}, nil
	for _, n in ipairs(list) do
		local c = copyTableSafe(n, true, true)
		c.allocMode = (n.ascendancyName and not n.isOnlyWeaponSet or n.type == "Keystone" or n.type == "Socket" or n.containJewelSocket) and 0 or p.mode or 0
		local raw = spec.tree.nodes[n.id]
		if n.isAttribute and raw and raw.options then
			local o = raw.options[n.id == p.id and p.option or spec.attributeIndex or 1]
			if o then spec:ReplaceNode(c, o) spec.tree:ProcessStats(c) attr = attr or o.dn end
		elseif n.isMultipleChoiceVariant and raw and raw.options and not spec.hashOverrides[n.id] then
			local o = raw.options[n.id == p.id and p.option or 1]
			if o then spec:ReplaceNode(c, o) end
		end
		set[c] = true
	end
	return set, attr
end
function A.treePath(json)
	local p, b, node = treeArgs(json)
	local ids = {}
	for _, n in ipairs(node and pathOf(b, node, p.mode or 0) or {}) do ids[#ids + 1] = n.id end
	local attr if node and not node.alloc and #ids > 0 then local _ _, attr = asAllocated(b, pathOf(b, node, p.mode or 0), p) end
	return { ids = ids, alloc = node and node.alloc or false, attr = attr }
end
-- Qué cambia en tus números con esa pasiva y su camino
function A.treeEffect(json)
	local p, b, node = treeArgs(json)
	local list, set = node and pathOf(b, node, p.mode or 0) or {}, {}
	if #list == 0 then return { rows = {} } end
	if node.alloc then for _, n in ipairs(list) do set[n] = true end else set = asAllocated(b, list, p) end
	local calc, base = b.calcsTab:GetMiscCalculator()
	local out = calc(node.alloc and { removeNodes = set } or { addNodes = set })
	local flags = flagsOf(b.calcsTab.mainEnv.player)
	return { rows = statRows(base, flags, out, flags, true) }
end
local function treeAnswer() if muted then return end return { photo = snapshot(), state = A.treeState() } end
local function keepTrial(side, b)
	if not (trial[side] and trial[side].spec == b.spec) then trial[side] = { spec = b.spec, state = b.spec:CreateUndoState() } end
end
function A.treeClick(json)
	local p, b, node = treeArgs(json)
	local spec = b.spec
	if not node then error("Esa pasiva no existe en este árbol") end
	local mode = node.ascendancyName and not node.isOnlyWeaponSet and 0 or p.mode or 0
	local global = node.type == "Keystone" or node.type == "Socket" or node.containJewelSocket
	b.treeTab.viewer = b.treeTab.viewer or {}
	keepTrial(p.side, b)
	local old = spec.allocMode
	spec.allocMode = mode
	local ok, err = pcall(function()
		if node.alloc and p.option and node.isAttribute then
			spec.attributeIndex = p.option; spec:SwitchAttributeNode(node.id, p.option); spec:BuildAllDependsAndPaths()
		elseif node.alloc and p.option and node.isMultipleChoiceVariant then
			spec:SwitchVariantNode(node.id, spec.tree.nodes[node.id].options[p.option].effectId); spec:BuildAllDependsAndPaths()
		elseif node.alloc then
			if node.isAttribute then spec.hashOverrides[node.id] = nil end
			spec:DeallocNode(node)
		else
			if not node.path then error("No hay un camino desde tu árbol hasta esa pasiva", 0) end
			if global and mode > 0 then error("Las piedras angulares y los engastes de joya usan puntos normales", 0) end
			if node.isOnlyWeaponSet and mode == 0 then error("Esa pasiva solo acepta puntos de un set de armas", 0) end
			if p.option and node.isAttribute then spec.attributeIndex = p.option; spec:SwitchAttributeNode(node.id, p.option) end
			if p.option and node.isMultipleChoiceVariant then spec:SwitchVariantNode(node.id, spec.tree.nodes[node.id].options[p.option].effectId) end
			spec:AllocNode(node)
			if not node.alloc then error("PoB no permite asignar esa pasiva desde aquí", 0) end
		end
	end)
	spec.allocMode = old
	if not ok then error(err, 0) end
	rebuild(b)
	return treeAnswer()
end
function A.treeReset()
	for side, t in pairs(trial) do
		local b = sideBuild(side)
		if b and b.spec == t.spec then t.spec:RestoreUndoState(t.state); rebuild(b) end
	end
	trial = {}
	return treeAnswer()
end
-- El personaje actual, tal como está, pasa a ser la build a seguir
function A.saveAsGoal()
	if not currentLoaded then error("Primero carga tu personaje") end
	local xml = build:SaveDB("Meta")
	if not xml then error("PoB no pudo guardar el personaje") end
	return { xml = xml }
end

-- Repite una orden al reabrir el motor, sin armar la respuesta
function A.silent(s)
	local action, param = s:match("^(%w+)\n(.*)$")
	muted = true
	local ok, err = pcall(A[action], param)
	muted = false
	if not ok then error(err, 0) end
	return true
end

function OV_call(action, param)
	local ok, res = xpcall(function() return A[action](param) end, function(e) return { msg = tostring(e), trace = debug.traceback("", 2) } end)
	if ok then return dkjson.encode({ ok = true, data = res }) end
	local msg = type(res) == "table" and res.msg or tostring(res)
	return dkjson.encode({ ok = false, error = clean((msg:gsub("^.-%.lua\"?%]?:%d+: ", ""))), trace = clean(type(res) == "table" and (res.msg .. res.trace) or "") })
end
