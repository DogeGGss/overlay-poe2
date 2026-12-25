-- Puente entre la app y el motor de Path of Building 2.
-- Aquí no hay fórmulas del juego: todos los números salen de PoB.
arg = {}
package.path = "../runtime/lua/?.lua;../runtime/lua/?/init.lua;" .. package.path
package.cpath = "../runtime/?.dll;" .. package.cpath
io.read = function() return nil end
print = function() end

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
local notes = {}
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
local SLOT_ES = { ["Weapon 1"] = "Arma", ["Weapon 2"] = "Mano izquierda", ["Weapon 1 Swap"] = "Arma (set 2)", ["Weapon 2 Swap"] = "Mano izquierda (set 2)", Helmet = "Casco", ["Body Armour"] = "Pecho", Gloves = "Guantes", Boots = "Botas", Amulet = "Amuleto", ["Ring 1"] = "Anillo izquierdo", ["Ring 2"] = "Anillo derecho", ["Ring 3"] = "Tercer anillo", Belt = "Cinturón", ["Flask 1"] = "Frasco de vida", ["Flask 2"] = "Frasco de maná" }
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
	return { name = clean(item.title or item.name), base = clean(item.baseName), rarity = item.rarity, mods = mods, unread = unread, reflects = reflects }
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
	return list
end

---------------------------------------------------------------- gemas y pasivas
local function groupsOf(b)
	local map, order = {}, {}
	for _, g in ipairs(b and b.skillsTab and b.skillsTab.socketGroupList or {}) do
		local main, gems = nil, {}
		for _, gem in ipairs(g.gemList or {}) do
			local ge = gem.grantedEffect or (gem.gemData and gem.gemData.grantedEffect)
			local name = ge and ge.name or gem.nameSpec
			if name and name ~= "" then
				gems[#gems + 1] = { name = clean(name), level = gem.level, quality = gem.quality, support = ge and ge.support and true or false }
				if not main and not (ge and ge.support) then main = clean(name) end
			end
		end
		if main and not map[main] then map[main] = gems; order[#order + 1] = main end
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
		for _, g in ipairs(gl or {}) do local c = have[g.name]; gems[#gems + 1] = { name = g.name, support = g.support, cur = c and c.level, goal = g.level, curQ = c and c.quality, goalQ = g.quality, state = c and "ok" or "falta" } end
		for _, g in ipairs(cur or {}) do if not want[g.name] then gems[#gems + 1] = { name = g.name, support = g.support, cur = g.level, curQ = g.quality, state = goal and "sobra" or "ok" } end end
		rows[#rows + 1] = { name = name, inCur = cur ~= nil, inGoal = gl ~= nil, gems = gems }
	end
	for _, n in ipairs(bo) do add(n) end
	for _, n in ipairs(ao) do add(n) end
	return rows
end
local TYPE_ES = { Notable = "Notable", Keystone = "Piedra angular", Normal = "Menor", Socket = "Engaste de joya", AscendClassStart = "Inicio", ClassStart = "Inicio" }
local function nodeInfo(node)
	local stats = {}
	for _, s in ipairs(node.sd or {}) do stats[#stats + 1] = clean(s) end
	return { id = node.id, name = clean(node.dn), type = TYPE_ES[node.type] or node.type, asc = node.ascendancyName and true or false, stats = stats }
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
local function loadouts()
	local list = {}
	if not goal then return list end
	for i, spec in ipairs(goal.treeTab.specList) do list[#list + 1] = clean(spec.title or ("Árbol " .. i)) end
	return list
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
local function snapshot()
	local a, b = currentLoaded and build.calcsTab.mainOutput or nil, goal and goal.calcsTab.mainOutput or nil
	local pa, pb = currentLoaded and build.calcsTab.mainEnv.player or nil, goal and goal.calcsTab.mainEnv.player or nil
	local names, seen = {}, {}
	for _, src in ipairs({ goal or false, currentLoaded and build or false }) do
		if src then for _, e in ipairs(skillEntries(src)) do if not seen[e.name] then seen[e.name] = true; names[#names + 1] = e.name end end end
	end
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
		loadouts = loadouts(), loadout = goal and goal.treeTab.activeSpec or 0,
		resist = resistRows(a, b), stats = statRows(a, flagsOf(pa), b, flagsOf(pb)), warnings = warnings(currentLoaded and build or nil),
		penalty = currentLoaded and (build.configTab.input.resistancePenalty or -60) or nil, penaltyFixed = penalty ~= nil,
		gear = gearList(), gems = gemList(), tree = treeDiff(), treeStats = treeStats(), notes = currentLoaded and notes or {}, squire = findSquireAny(), all = all, engine = launch.versionNumber or "?",
	}
end

---------------------------------------------------------------- lectura del personaje que manda GGG
-- Cada cosa que no se puede leer queda anotada: un ítem no debe desaparecer en silencio.
local RARITY = { normal = 0, magic = 1, rare = 2, unique = 3, relic = 9, foil = 9 }
local KNOWN_FRAME = { [0] = true, true, true, true, [9] = true, [10] = true, [11] = true, [12] = true, [13] = true, [14] = true }
local INV_ES = { Weapon = "Arma", Offhand = "Mano izquierda", Weapon2 = "Arma (set 2)", Offhand2 = "Mano izquierda (set 2)", Helm = "Casco", BodyArmour = "Pecho", Gloves = "Guantes", Boots = "Botas", Amulet = "Amuleto", Ring = "Anillo izquierdo", Ring2 = "Anillo derecho", Ring3 = "Tercer anillo", Belt = "Cinturón" }
local STAND_IN = { Helm = "Helmet", BodyArmour = "Body Armour", Gloves = "Gloves", Boots = "Boots", Amulet = "Amulet", Ring = "Ring", Ring2 = "Ring", Ring3 = "Ring", Belt = "Belt" }
local function plain(s) return (tostring(s or ""):gsub("%[([^%]|]*)|?([^%]]*)%]", function(a, b) return b ~= "" and b or a end)) end
local function prepareItem(it, squire)
	it.name, it.typeLine, it.ilvl = it.name or "", it.typeLine or it.baseType or "", it.ilvl or 0
	local inv = tostring(it.inventoryId or ""):gsub("^MercenaryCompanion", "")
	local label = INV_ES[inv]
	if not label then return end
	if squire then label = label .. " del Squire" end
	if not KNOWN_FRAME[it.frameType or -1] then
		local text = tostring(it.rarity or it.frameTypeId or ""):lower()
		for word, id in pairs(RARITY) do if text:find(word, 1, true) then it.frameType = id end end
		if not KNOWN_FRAME[it.frameType or -1] then it.frameType = it.name ~= "" and 2 or 0 end
	end
	local function base(name) return name and data.getItemBase(sanitiseText(name)) and sanitiseText(name) or nil end
	local found = base(it.typeLine) or base(it.baseType)
	if not found then
		local best
		for name in pairs(data.itemBasesByName) do if it.typeLine:find(name, 1, true) and (not best or #name > #best) then best = name end end
		found = best
	end
	if found then
		if it.name ~= "" then it.typeLine = found end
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
local function importChar(c)
	notes = {}
	for _, it in ipairs(c.equipment) do prepareItem(it) end
	for _, it in ipairs(c.squire or {}) do prepareItem(it, true) end
	for _, it in ipairs(c.jewels) do it.name, it.typeLine, it.ilvl = it.name or "", it.typeLine or it.baseType or "", it.ilvl or 0 end
	for _, s in ipairs(c.skills) do s.typeLine = s.typeLine or s.baseType or "" end
	local tab, known = build.importTab, main:LoadTree(latestTreeVersion).nodes
	local unknown = 0
	for _, id in ipairs(c.passives.hashes) do if not known[id] then unknown = unknown + 1 end end
	if unknown > 0 then notes[#notes + 1] = ("PoB no conoce %d de tus pasivas y no las cuenta"):format(unknown) end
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
	local lost = 0
	for _, id in ipairs(c.passives.hashes) do if known[id] and not build.spec.allocNodes[id] then lost = lost + 1 end end
	for _, list in pairs(c.passives.specialisations) do for _, id in ipairs(list) do if known[id] and not build.spec.allocNodes[id] then lost = lost + 1 end end end
	if lost > 0 then notes[#notes + 1] = ("PoB no pudo conectar %d de tus pasivas y no las cuenta"):format(lost) end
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
	notes = {}
	if not isBuildXml(xml) then error("El archivo no parece una build de Path of Building 2") end
	loadBuildFromXML(xml, "Actual")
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
function A.loadout(v)
	if not goal then return snapshot() end
	local i = tonumber(v)
	local spec = goal.treeTab.specList[i]
	if not spec then return snapshot() end
	local title = spec.title or "Default"
	local link = title:match("{([%w,]+)}")
	goal.treeTab:SetActiveSpec(i, true)
	local function match(order, sets, set)
		if #order < 2 then return end
		for _, id in ipairs(order) do
			local t = sets[id].title or "Default"
			local tl = t:match("{([%w,]+)}")
			if t == title or (link and tl and (tl == link or link:find(tl, 1, true) or tl:find(link, 1, true))) then set(id); return end
		end
	end
	match(goal.itemsTab.itemSetOrderList, goal.itemsTab.itemSets, function(id) goal.itemsTab:SetActiveItemSet(id, true) end)
	match(goal.skillsTab.skillSetOrderList, goal.skillsTab.skillSets, function(id) goal.skillsTab:SetActiveSkillSet(id, true) end)
	match(goal.configTab.configSetOrderList, goal.configTab.configSets, function(id) goal.configTab:SetActiveConfigSet(id, false, true) end)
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
local function run(b, gi, si, set)
	local calcs, group = b.calcsTab.calcs, b.skillsTab.socketGroupList[gi]
	local old = group and group.mainActiveSkill
	if group and si then group.mainActiveSkill = si end
	wipeGlobalCache()
	local ok, env = pcall(function()
		local env = calcs.initEnv(b, "CALCULATOR", { mainSocketGroup = gi, weaponSet = set })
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
						names[#names + 1] = { name = ge.name, only = setLabel(b, group) ~= "Todos los sets", hit = v.hit, dps = v.dps }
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
		res.sets[n] = { n = n, main = itemInfo(slotItem(b, "Weapon 1" .. suffix)), off = itemInfo(slotItem(b, "Weapon 2" .. suffix)), skills = names, points = points, stats = nodeStats(nodes), active = b.itemsTab.activeItemSet.weaponSet == n }
	end
	local x, y = outs[1], outs[2]
	if x and y then
		local both, rows = x.same and y.same, {}
		for _, r in ipairs(statRows(x.out, x.flags, y.out, y.flags, true)) do
			if both or (r.cat ~= "Daño" and r.cat ~= "Costos" and r.cat ~= "Esbirros") then rows[#rows + 1] = r end
		end
		res.rows, res.damage = rows, both and mainSkillName(b) or nil
	end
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
function A.item(text)
	if not currentLoaded then error("Primero carga tu personaje") end
	if text:find("Clase de objeto", 1, true) or text:find("Rareza:", 1, true) then error("El ítem está en español. PoB solo entiende ítems copiados con el juego en inglés") end
	if not text:find("Rarity:", 1, true) then error("Lo copiado no parece un ítem. Pon el cursor sobre un ítem y presiona Ctrl+C") end
	local ok, item = pcall(function() return new("Item"):Item((text:gsub("\r", ""))) end)
	if not ok or not item.base then error("PoB no reconoce este ítem") end
	pcall(function() item:NormaliseQuality() end)
	item:BuildModList()
	local slots = {}
	for _, slot in ipairs(build.itemsTab.orderedSlots) do
		local shown = slot:IsShown()
		if shown and not slot.inactive and build.itemsTab:IsItemValidForSlot(item, slot.slotName) then
			local ok2, rows, base, out = pcall(compareWith, { repSlotName = slot.slotName, repItem = item })
			if ok2 then slots[#slots + 1] = { slot = slot.slotName, label = slotLabel(slot.slotName), cur = itemInfo(slotItem(build, slot.slotName)), rows = rows, effect = effect(base, out) } end
		end
	end
	if #slots == 0 then error("Tu personaje no tiene una ranura para este ítem") end
	return { item = itemInfo(item), slots = slots }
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
				if ok then local e = effect(base, out); list[#list + 1] = { kind = "Equipo", name = slotLabel(slot.slotName) .. ": " .. clean(want.title or want.name), dps = e.dps, ehp = e.ehp, res = e.res } end
			end
		end
	end
	for id, n in pairs(goal.spec.allocNodes) do
		if (n.type == "Notable" or n.type == "Keystone") and not build.spec.allocNodes[id] and build.spec.nodes[id] then
			local ok, out = pcall(calc, { addNodes = { [build.spec.nodes[id]] = true } })
			if ok then local e = effect(base, out); list[#list + 1] = { kind = "Pasiva", name = clean(n.dn), dps = e.dps, ehp = e.ehp, res = e.res } end
		end
	end
	table.sort(list, function(x, y)
		local sx, sy = (x.dps or 0) + (x.ehp or 0), (y.dps or 0) + (y.ehp or 0)
		if sx ~= sy then return sx > sy end
		return x.name < y.name
	end)
	return { list = list }
end

function OV_call(action, param)
	local ok, res = xpcall(function() return A[action](param) end, function(e) return { msg = tostring(e), trace = debug.traceback("", 2) } end)
	if ok then return dkjson.encode({ ok = true, data = res }) end
	local msg = type(res) == "table" and res.msg or tostring(res)
	return dkjson.encode({ ok = false, error = clean((msg:gsub("^.-%.lua\"?%]?:%d+: ", ""))), trace = clean(type(res) == "table" and (res.msg .. res.trace) or "") })
end
