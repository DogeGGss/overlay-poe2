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
	AverageHit = "Golpe promedio", AverageDamage = "Daño promedio", AverageBurstDamage = "Daño promedio de ráfaga", WarcryCastTime = "Tiempo de grito", ChannelTime = "Tiempo de canalización",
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
local function itemInfo(item)
	if not item then return nil end
	local mods = {}
	for _, listName in ipairs({ "enchantModLines", "runeModLines", "implicitModLines", "explicitModLines" }) do
		for _, line in ipairs(item[listName] or {}) do
			local ok, shown = pcall(function() return item:CheckModLineVariant(line) end)
			if not ok or shown then mods[#mods + 1] = clean(itemLib.formatModLine and itemLib.formatModLine(line) or line.line) end
		end
	end
	return { name = clean(item.title or item.name), base = clean(item.baseName), rarity = item.rarity, mods = mods }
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
			if a or b then list[#list + 1] = { slot = slot.slotName, label = slotLabel(slot.slotName), cur = itemInfo(a), goal = itemInfo(b) } end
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
local function warnings(b)
	local list, o = {}, b and b.calcsTab.mainOutput
	if not o then return list end
	for _, at in ipairs({ { "Str", "Fuerza" }, { "Dex", "Destreza" }, { "Int", "Inteligencia" } }) do
		local req, have = o["Req" .. at[1]] or 0, o[at[1]] or 0
		if type(req) == "number" and req > have then list[#list + 1] = ("Te faltan %d de %s para lo que llevas puesto"):format(math.ceil(req - have), at[2]) end
	end
	if (o.SpiritUnreserved or 0) < 0 then list[#list + 1] = ("Te pasas %d de espíritu"):format(-o.SpiritUnreserved) end
	return list
end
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
		gear = gearList(), gems = gemList(), tree = treeDiff(), all = all, engine = launch.versionNumber or "?",
	}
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
	tab:ImportPassiveTreeAndJewels(c)
	tab:ImportItemsAndSkills(c)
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
