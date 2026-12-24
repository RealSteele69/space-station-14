#!/usr/bin/env python3
"""
Claw Command - regenerates the "safe present" gift pools.

Walks every entity prototype under Resources/Prototypes (resolving parents), keeps only items that are harmless fun
(no weapons, antag/admin gear, ID/access, armour, impersonation uniforms, harmful reagents, mobs, organs, ...) and
sorts them into themed entity tables that PresentRandom draws from.

Food, drinks and clothes only count when they are special: food that takes real work (many ingredients or several
cooking steps, never slices or vending-machine snacks), drinks that are rare bottles or complicated cocktails, and
clothes nobody can just pick from the loadout menu. Dull bulk (single playing cards, dice, plain bedsheets, manuals,
flipped-cap variants, department socks...) is left out too.

The same rules also feed the unsafe "any item" presents (PresentRandomUnsafe / Insane, RandomGiftSystem): this
script writes the PresentGiftSpecialGoods dataset (every special food, drink and clothing item, safe or not) and the
PresentGiftBloat dataset (everything else that is just filler), and RandomGiftSystem leaves out any food, drink or
clothing not on the first list and anything on the second.

Usage (from the repo root, needs PyYAML):
    python Tools/generate_present_tables.py

Output: Resources/Prototypes/_ClawCommand/Seasonal/present_gift_tables.yml (overwritten).
Pass --report to also print every category's contents for review.

To keep an item out, add it to ID_SKIP. To keep a whole family out, extend the filters below. The hand-curated
"classic" table and the overall category weights live in the TABLE_* constants at the bottom.
"""
import argparse
import collections
import os
import re
import sys

import yaml

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
PROTOS = os.path.join(ROOT, 'Resources', 'Prototypes')
OUT = os.path.join(PROTOS, '_ClawCommand', 'Seasonal', 'present_gift_tables.yml')


# ----------------------------------------------------------------------------------------------------------- loading
class _Loader(yaml.SafeLoader):
    pass


def _tagged(loader, suffix, node):
    if isinstance(node, yaml.MappingNode):
        d = loader.construct_mapping(node, deep=True)
        d['!type'] = suffix.replace('type:', '')
        return d
    if isinstance(node, yaml.SequenceNode):
        return loader.construct_sequence(node, deep=True)
    return loader.construct_scalar(node)


_Loader.add_multi_constructor('!', _tagged)


OTHER_TYPES = ('loadout', 'startingGear', 'vendingMachineInventory', 'microwaveMealRecipe', 'reaction')


def load_prototypes():
    raw, reagents, categories = {}, {}, {}
    other = {t: {} for t in OTHER_TYPES}
    for dp, _, fs in os.walk(PROTOS):
        for f in fs:
            if not f.endswith('.yml'):
                continue
            path = os.path.join(dp, f)
            try:
                with open(path, encoding='utf-8-sig') as fh:
                    docs = yaml.load(fh, Loader=_Loader)
            except Exception as e:  # a few files use characters PyYAML rejects; none of them hold items
                print('skipping unparsable %s (%s)' % (os.path.relpath(path, PROTOS), str(e).splitlines()[0]),
                      file=sys.stderr)
                continue
            if not isinstance(docs, list):
                continue
            for d in docs:
                if not isinstance(d, dict) or not isinstance(d.get('id'), str):
                    continue
                t = d.get('type')
                if t == 'entity':
                    d['_file'] = os.path.relpath(path, PROTOS).replace('\\', '/')
                    raw[d['id']] = d
                elif t == 'reagent':
                    reagents[d['id']] = d
                elif t == 'entityCategory':
                    categories[d['id']] = d
                elif t in other:
                    other[t][d['id']] = d
    return raw, reagents, categories, other


def _parents(d):
    p = d.get('parent')
    return [] if p is None else p if isinstance(p, list) else [p]


def resolve_entities(raw):
    memo = {}

    def resolve(i, stack=()):
        if i in memo:
            return memo[i]
        d = raw.get(i)
        if d is None or i in stack:
            return None
        comps, cats = {}, set()
        name = suffix = None
        for par in _parents(d):
            r = resolve(par, stack + (i,))
            if r is None:
                continue
            for k, v in r['components'].items():
                if k in comps and isinstance(comps[k], dict) and isinstance(v, dict):
                    comps[k] = {**comps[k], **v}
                else:
                    comps[k] = v
            cats |= set(r['categories'])
            name = name or r['name']
            suffix = suffix or r['suffix']
        for c in d.get('components') or []:
            if isinstance(c, dict) and 'type' in c:
                t = c['type']
                comps[t] = {**comps[t], **c} if isinstance(comps.get(t), dict) else c
        cats |= set(d.get('categories') or [])
        r = memo[i] = {
            'id': i, 'file': d['_file'], 'abstract': bool(d.get('abstract')),
            'name': d.get('name', name), 'suffix': d.get('suffix', suffix),
            'categories': cats, 'components': comps,
        }
        return r

    return {i: r for i in raw if (r := resolve(i))}


def resolve_reagent_groups(reagents):
    def group(i, seen=()):
        d = reagents.get(i) or {}
        if 'group' in d:
            return d['group']
        for p in _parents(d):
            if p not in seen and (g := group(p, seen + (i,))):
                return g
        return None

    return {i: group(i) for i in reagents}


# ---------------------------------------------------------------------------------------------- special and bloat
# Food without a cooking recipe that is still a treat worth gifting (luxury, seasonal, hand-made confections).
SPECIAL_FOOD = {
    'FoodBlackCaviar', 'FoodRedCaviar', 'FoodChocolateBunny', 'FoodChocolateOrange', 'FoodChocolateCoin',
    'FoodFudgeDice', 'FoodChocolateDippedStrawberry', 'FoodChocolateDippedBanana', 'FoodFrozenBananaSplit',
    'FoodFrozenHonkdae', 'FoodFrozenSundae', 'FoodFrozenCherryShake', 'FoodFrozenBlueCherryShake', 'FoodMealMemoryleek',
    'FoodJellyDuff', 'FoodBreadVolcanic', 'FoodTobiko', 'FoodFunaHosomaki', 'FoodFunaNigiri', 'FoodPSBBarWonka',
}
# Sealed drinks that come in kitchen-ingredient packaging (jugs, cartons, juiceboxes): only these few are special.
SPECIAL_BASIC_DRINKS = {'DrinkMeadJug', 'DrinkEggnogBottleFull'}
# Drinks always worth gifting, whatever their recipe: the house specials.
SPECIAL_DRINKS = {'DrinkClawtailGlass', 'DrinkKiraSpecial'}
BASIC_DRINK = re.compile(r'Jug$|Carton|Juicebox|^Oil|Water|Milk|Bottle(Random)?$')
NOT_FOOD = re.compile(r'Slice|Trash|Moldy|Burnt|Raw|Open$|Batch$|Dough|Batter|Bun(Top|Bottom)?$|Base$')

# Clothing variants and job gear that are just bulk, even when no loadout offers them.
CLOTHING_BLOAT = re.compile(
    r'Flipped$|Opened$|Toggled$|Unzipped$|Rolled(Up|Down)?$|Down$|Up$|Hood(Bio|Chaplain)|^BoxFolder|'
    r'^ClothingUnderSocks(Bartender|Chaplain|Chef|Chemists|Courier|Engi|Epi|Logis|Medic|Musician|ParaMedic|Plain|'
    r'Service|Normal|Short)|^ClothingBelt(Chef|Janitor|Janimaid|Medical|Plant|Utility)|^ClothingShoesBootsWinter'
    r'(Genetics|Hydro|Jani|Viro|Web)|^ClothingOuterWinter(Gen|Viro|Web)|^ClothingUniformRandom|GasMuffled|'
    r'HospitalGown|^ClothingOuterApron$|HarnessSafety|^ClothingUniformJump(suit|skirt)(Genetics|Virology)$')

# Everything else that is filler (plus admin/debug tools), in any present.
BLOAT_ID = re.compile(
    r'^CardSc|^Card(Base|HandBase|DeckBase|BoxBase)\w*$|^d\d+Dice|PercentileDie|Battlemap$|^PlushieLizardJob|'
    r'^(Double)?Bedsheet(Black|Blue|Brown|Green|Grey|Orange|Purple|Red|White|Yellow|Pink|Medical|Med|CE|CMO|Cap|HOP|'
    r'HOS|RD|Chaplain)$|^Book(Atmos|Engineers|Chemical|Medical|Scientists|Bartenders|HowToCook|HowToKeep|HowToSurvive|'
    r'AILaw|Map|Names|Morgue|Cafe)|^Candle\w*Small$|^PaperStickyNote|^BoxFolder|^Scrap[A-Z]|Empty$|^Crayon(?!Box)[A-Z]|Trash|'
    r'^(Black|White)(Bishop|Knight|Pawn|Queen|Rook|King)$|TabletopPiece$|^Checker(Piece|Crown)|StationBeacon|'
    r'^PottedPlant\d+$|Spent$|^Cigarette|'
    # Not filler but never a present: admin and debug tools.
    r'Debug|Admin|Admeme')
# Machine parts and other bulk the unsafe presents would otherwise be full of.
BLOAT_COMPONENTS = {'Seed', 'FloorTile', 'Paper', 'Produce', 'Crayon', 'Circuitboard', 'MachineBoard', 'ComputerBoard',
                    'NavMapBeacon', 'BorgModule', 'LightBulb'}


class Specials:
    """Decides which food, drinks and clothes are special enough to gift, and what is plain filler."""

    def __init__(self, entities, other):
        self.E = entities
        self.loadout = self._loadout_items(other)
        self.vendor = self._vendor_items(other)
        self.recipe = {}
        for d in other['microwaveMealRecipe'].values():
            if isinstance(d.get('result'), str):
                self.recipe.setdefault(d['result'], d)
        self.reactions = collections.defaultdict(list)
        for d in other['reaction'].values():
            for product in d.get('products') or {}:
                self.reactions[product].append(d)

    @staticmethod
    def _loadout_items(other):
        gear = other['startingGear']

        def from_gear(gid, seen=()):
            d = gear.get(gid) or {}
            out = set(v for v in (d.get('equipment') or {}).values() if isinstance(v, str))
            for v in (d.get('storage') or {}).values():
                out |= {x for x in (v or []) if isinstance(x, str)}
            out |= {x for x in (d.get('inhand') or []) if isinstance(x, str)}
            for par in _parents(d):
                if par not in seen:
                    out |= from_gear(par, seen + (gid,))
            return out

        items = set()
        for d in other['loadout'].values():
            items |= {v for v in (d.get('equipment') or {}).values() if isinstance(v, str)}
            for v in (d.get('storage') or {}).values():
                items |= {x for x in (v or []) if isinstance(x, str)}
            if isinstance(d.get('startingGear'), str):
                items |= from_gear(d['startingGear'])
        return items

    @staticmethod
    def _vendor_items(other):
        items = set()
        for d in other['vendingMachineInventory'].values():
            for key in ('startingInventory', 'emaggedInventory', 'contrabandInventory'):
                inv = d.get(key)
                if isinstance(inv, dict):
                    items |= set(inv)
        return items

    def _cook_depth(self, i, seen=()):
        d = self.recipe.get(i)
        if not d or i in seen:
            return 0
        sub = [self._cook_depth(x, seen + (i,)) for x in (d.get('solids') or {})]
        return 1 + max(sub, default=0)

    def hard_to_cook(self, i):
        """Many ingredients, or several cooking steps (a cake built on a cake built on batter)."""
        d = self.recipe.get(i)
        if not d:
            return False
        n = len(d.get('solids') or {}) + len(d.get('reagents') or {})
        depth = self._cook_depth(i)
        return n >= 4 or depth >= 3 or (depth >= 2 and n >= 2)

    def _reactants(self, d):
        return [r for r, v in (d.get('reactants') or {}).items() if not (isinstance(v, dict) and v.get('catalyst'))]

    def hard_to_mix(self, reagent):
        """Even its easiest recipe takes three or more ingredients."""
        recipes = self.reactions.get(reagent)
        return bool(recipes) and min(len(self._reactants(d)) for d in recipes) >= 3

    @staticmethod
    def kind(e):
        """'food', 'drink' or 'clothing' for the goods these rules are about, else None. Plenty of other things can be
        worn (plushies on the head, guns on a belt, lollipops as a mask): clothing means the clothing folders."""
        comps, f = e['components'], e['file']
        # Cloth is edible too (moths eat it), so food and drink go by the consumables folders, not by Edible alone.
        if 'Edible' in comps and ('/Consumable/' in f or f.startswith('_ClawCommand/Seasonal/') and 'Clothing' not in comps):
            return 'drink' if '/Drinks/' in f or e['id'].startswith('Drink') else 'food'
        if 'Clothing' in comps and '/Clothing/' in f and 'lushie' not in f and '/Fun/' not in f:
            return 'clothing'
        return None

    def special(self, e, reagents):
        """Whether a food, drink or clothing item is worth gifting. Other items are always 'special'."""
        i, kind = e['id'], self.kind(e)
        if kind is None:
            return True
        if kind == 'clothing':
            return i not in self.loadout and not CLOTHING_BLOAT.search(i)
        if i in self.vendor:
            return False
        if kind == 'food':
            return i in SPECIAL_FOOD or (not NOT_FOOD.search(i) and self.hard_to_cook(i))
        # drinks: never kitchen packaging (jugs, cartons, juiceboxes); otherwise a complicated cocktail in any
        # container, or a sealed bottle or can no vending machine sells
        if i in SPECIAL_DRINKS:
            return True
        if BASIC_DRINK.search(i) and i not in SPECIAL_BASIC_DRINKS:
            return False
        if reagents and self.hard_to_mix(reagents[0]):
            return True
        # Not a complicated mix: only a sealed bottle or can (one that opens) counts, never a poured glass of juice.
        return bool(reagents) and 'Openable' in e['components']

    @staticmethod
    def bloat(e):
        """Filler nobody is excited to unwrap: single cards, dice, plain bedsheets, manuals, seeds, tiles..."""
        comps, i = e['components'], e['id']
        if BLOAT_ID.search(i):
            return True
        # Loose papers, seeds, tiles, raw crops; books are paper too, but they're keepers.
        if set(comps) & BLOAT_COMPONENTS and not i.startswith('Book'):
            return True
        # Loose ammo without a gun to fire it.
        if ('BallisticAmmoProvider' in comps or 'CartridgeAmmo' in comps) and 'Gun' not in comps:
            return True
        # Not by the Trash tag: full bottles inherit it from the bottle they become once empty.
        return 'Stack' in comps and bool(re.search(r'\d$|Lingering|Single', i))


# ----------------------------------------------------------------------------------------------------------- filters
def tokens(s):
    return set(re.findall(r'[A-Z]+(?=[A-Z][a-z]|\d|$)|[A-Z]?[a-z]+|\d+', s))


# Any of these components means the item is a weapon, antag/admin tool, access, armour, mob, loot box, ...
BANNED_COMPONENTS = {
    'Gun', 'Explosive', 'ExplodeOnTrigger', 'TimerTrigger', 'OnUseTimerTrigger', 'Implanter', 'Injector', 'Hypospray',
    'Store', 'RingerUplink', 'Pda', 'IdCard', 'PresetIdCard', 'Access', 'AccessReader', 'MindContainer', 'MobState',
    'GhostRole', 'GhostTakeoverAvailable', 'Body', 'Organ', 'StealTarget', 'Contraband', 'Circuitboard', 'MachineBoard',
    'ComputerBoard', 'BorgModule', 'EncryptionKey', 'SiliconLawProvider', 'AnomalyCore', 'EnergySword',
    'ItemToggleMeleeWeapon', 'Reflect', 'Jetpack', 'Magboots', 'NoSlip', 'ChameleonClothing', 'Unremoveable',
    'SelfUnremovableClothing', 'CursedClothing', 'SelfEquipOnly', 'BloodCultItem', 'UnholyItem', 'Nullrod',
    'PassiveDamage', 'RadiationSource', 'MeleeChemicalInjector', 'SolutionInjectOnEmbed', 'StaminaDamageOnHit',
    'StaminaDamageOnCollide', 'Execution', 'Headset', 'EncryptionKeyHolder', 'ShowJobIcons', 'ShowMindShieldIcons',
    'ShowCriminalRecordIcons', 'ShowHealthBars', 'ShowHealthIcons', 'ShowContrabandDetails', 'NightVision',
    'ThermalVision', 'FlashImmunity', 'PressureProtection', 'ExplosionResistance', 'StaminaResistance', 'Insulated',
    'SpawnItemsOnUse', 'SpawnTableOnUse', 'RandomGift', 'GasTank', 'Pill', 'BadFood', 'Seed', 'Smokable', 'Cigar',
    'IgnitionSource', 'Welder', 'Spray', 'Stamp', 'Polymorphable', 'Actions', 'LimitedCharges', 'Flash', 'Stunbaton',
    'Emag', 'Prying', 'SpawnAfterInteract', 'EmbeddableProjectile', 'Projectile', 'Uplink', 'IntrinsicRadioReceiver',
    'ActiveRadio', 'Healing', 'Defibrillator', 'Spellbook', 'Teleporter', 'HandTeleporter', 'Portal', 'Anomaly',
    'Singularity', 'DeleteOnTrigger', 'SmokeOnTrigger', 'SpawnOnTrigger', 'ParticleEmitter', 'LightningTarget',
    'StationAiWhitelist', 'CartridgeLoader', 'BatteryAmmoProvider', 'BallisticAmmoProvider', 'CartridgeAmmo',
    'GunWieldBonus', 'Blocking', 'MultiHandedItem', 'Wieldable', 'IncreaseDamageOnWield', 'Absorbent', 'Fish',
    'FishingRod', 'UnclaimedOre', 'MiningPoints', 'Material', 'Stack', 'DivineIntervention', 'VendingMachineRestock',
    'Flatpack', 'Dumpable', 'PowerCell', 'LightBulb', 'ToolTileCompatible', 'FloorTile', 'NavMapBeacon', 'WarpPoint',
}
# Clothing with pre-filled pockets/belts could smuggle anything in.
CLOTHING_BANNED_COMPONENTS = {'StorageFill', 'ContainerFill', 'EntityTableContainerFill'}
# Component-name words (CamelCase tokens) that mark antag/admin/dangerous behaviour.
BANNED_COMPONENT_WORDS = {
    'Implanter', 'Explode', 'Smoke', 'Ignite', 'Ignition', 'Shock', 'Stun', 'Possession', 'Psionic', 'Heretic',
    'Changeling', 'Cult', 'Revenant', 'Wraith', 'Blob', 'Vampire', 'Bloodsucker', 'Devil', 'Ninja', 'Wizard', 'Spell',
    'Xeno', 'Abductor', 'Slasher', 'Implant', 'Grenade', 'Mine', 'Bomb', 'Emp', 'Stealth', 'Chameleon', 'Thief',
    'Thieving', 'Supermatter', 'Bluespace', 'Teleport', 'Portal', 'Uplink', 'Syndicate', 'Nuke', 'Admin', 'Debug',
    'Shadekin', 'Rune', 'Gib', 'Zombie', 'Possess', 'Curse', 'Soul',
}
COMPONENT_OK = {'EmitSoundOnTrigger', 'UseDelayOnTrigger', 'UseDelayTriggerCondition', 'ZombificationResistance',
                'ZombieImmune', 'EmitSoundOnUse', 'MineableOre'}
BANNED_ID_TOKENS = {
    'Admin', 'Debug', 'Syndicate', 'Syndi', 'Syndie', 'Nuke', 'Nukie', 'Nukeops', 'Ninja', 'Wizard', 'Cult', 'Cultist',
    'Heretic', 'Changeling', 'Ling', 'Revenant', 'Wraith', 'Abductor', 'Xeno', 'Blob', 'Vampire', 'Bloodsucker', 'Devil',
    'Slasher', 'Centcom', 'CentCom', 'Centcomm', 'CentComm', 'ERT', 'Deathsquad', 'DeathSquad', 'Death', 'Captain',
    'HoS', 'Hos', 'Warden', 'Command', 'Blueshield', 'Magistrate', 'Security', 'Sec', 'Detective', 'Brigmedic',
    'Unremoveable', 'Infinite', 'Test', 'Dummy', 'Spawner', 'Mapping', 'Marker', 'Fake', 'Mime', 'Pirate', 'Mercenary',
    'Merc', 'Ancient', 'Ruin', 'Elite', 'Spetsnaz', 'Military', 'Combat', 'Tactical', 'Riot', 'Bulletproof', 'Armored',
    'Armor', 'Swat', 'Hardsuit', 'Eva', 'EVA', 'Space', 'Shadekin', 'Psionic', 'Mantis', 'Insulated', 'Cosmic',
    'Lavaland', 'Necropolis', 'Legion', 'Ashwalker', 'Clockwork', 'Ratvar', 'Narsie', 'Bloodcult', 'Rune', 'Grenade',
    'Bomb', 'Explosive', 'Thermite', 'Plasma', 'Uranium', 'Radioactive', 'Holo', 'Hologram', 'Ghost', 'Soul', 'Zombie',
    'Rat', 'King', 'Cursed', 'Possessed', 'Haunted', 'Prisoner', 'Spider', 'Clan', 'Tgmc', 'Rmc', 'RMC', 'Marine',
    'Event',
}
BANNED_NAME = re.compile(r'admin|debug|do not map|unremov|syndi|nukie|nuclear operative|ninja|wizard|cult|heretic|'
                         r'changeling|revenant|wraith|abductor|xeno|blob|vampire|devil|slasher|deathsquad|death squad|'
                         r'centcom|ert |emergency response|captain|warden|security|admeme|infinite|unbreakable|'
                         r'ghost role|cursed|possessed|bluespace|lavaland|necropolis|psionic', re.I)
BANNED_PATHS = ('/Blob/', '/BloodCult/', '/CosmicCult/', '/Heretic/', '/Devil/', '/Vampire/', '/Psionics/', '/Wraith/',
                '/Slasher/', '/SlaughterDemon/', '/Changeling/', '/Lavaland/', '/Body/', '/Mobs/', '/Deathsquad/',
                '/Markers/', '/Weapons/', '/AdvancedXenos/', '/Shadekin/', '/Catalog/', 'Halloween/magic',
                'acquisition_slips', 'Specific/Chemistry', 'Specific/Medical', 'Specific/Security', 'Specific/Salvage',
                'Specific/Research', 'Specific/Robotics', 'Specific/Atmos', 'Devices/')

# Clothing that is department-head, security, military, faction or otherwise impersonation-bait, plus utility items
# that happen to fit a clothing slot.
CLOTHING_TOKENS = {t.lower() for t in '''
    Assault Army Minuteman Minute MinuteMan MinuteBoy MinuteWoman Helmet Officer Special Force Police USSP Prison Guard
    Militia Marshal General Comissar Commissar Sona DSO SRT Corpsman CE CMO RD QM LO CC Chief Justice Exoskeleton Elysium
    Areopagite Templar Shield Cruenta Sacerdos Gorka Epsilon Eta Upsilon Thunderdome Inspector Sheriff Senior Supervisor
    Director Dir SCP GOC Nu Zeta Class Alpha Peresvet Fifth Xx Raay Monolith Vl Squad Operator Regular Stormdivision
    Storm Soldier Armband Major Hud Thermal Jump Moon Power Powerglove Configurator Multitool Card Recharger Tablet
    Appraisal Beacon Holster Sheath Quiver Harmpack Tank Muzzle Webbing NDA Adjutant Mystagogue Sign Wet Storage
    Gladiator Champion Herald Supreme Goliath Void Bloody Bounty Stalker Hired Sith Vader Imperial Robohands Sterile
    Stethoscope Medal Cargomedal Engineermedal Medicalmedal Sciencemedal Lawyerbadge Bling Diamond Gold Silver Ring Band
'''.split()}
CLOTHING_SUBSTR = re.compile(r'HoP|HOP|HoS|HOS|CMO|RND|QM|CE[A-Z]|Chief|Captain|Bedsheet|IDCard|HeadOfPersonel|'
                             r'Headofpersonnel|ExecutiveID|DSO|TimePortal|_|Hop(?![a-z])')
CLOTHING_SUBSTR_I = re.compile(r'epsilon|upsilon|eta10|goc|ussp|scp|centcom|administration|epihead|stormdivision',
                               re.I)

# Reagents: whole groups that are fine, single extras that are fine, and food/drink-group reagents that are not.
REAGENT_GROUPS_OK = {'Drinks', 'Foods', 'MilkShakes', 'FrozenTreats'}
REAGENTS_OK = {'Fat', 'Cellulose', 'Ice', 'Fiber', 'Theobromine', 'Laughter', 'Bicaridine', 'Kelotane', 'Dermaline',
               'Dylovene', 'Omnizine', 'Tricordrazine', 'Oculine', 'Saline', 'Dexalin', 'Hyronalin',
               'PulpedBananaPeel', 'Water', 'Iron', 'Carbon', 'Potassium'}
REAGENTS_BAD = {
    'ArsonistsBrew', 'Brainbomb', 'BugZapper', 'JellWyrm', 'JuiceBerryPoison', 'Lean', 'NuclearCola', 'OilDrum',
    'OpsShine', 'PoisonWine', 'Mayojito', 'FourteenLoko', 'Gunmetal', 'Silencer', 'Mimeosa', 'CogChamp',
    'ChangelingSting', 'AtomicBomb', 'ThreeMileIsland', 'GargleBlaster', 'ToxinsSpecial', 'ManhattanProject', 'Singulo',
    'SyndicateBomb', 'BacchusBlessing', 'Godka', 'Neurotoxin', 'Hooch', 'Moonshine', 'DeathFlip', 'Rewriter',
    'AlienBrainHemorrhage', 'Nausium', 'UncookedAnimalProteins', 'SyndicateEggnog', 'SyndicateTea',
    'SyndicateTeaPowder', 'SyndicatesOverseer', 'DevilsKiss', 'DemonsBlood', 'Graveyard', 'LavalSpit', 'AcidSpit',
    'Antifreeze', 'HealthViolation', 'Enzyme', 'Absinthe', 'Ethanol', 'Booger', 'Mothamphetamine', 'SurferOnAcid',
    'Darkbrew', 'Voltage',
}

FOOD_FILE_SKIP = ('meat', 'produce', 'ingredients', 'egg.yml', 'condiments', 'Containers/bowl', 'coffee_beans',
                  'powder_containers', 'exotic_meats', 'cottonburger', 'synth_snacks', 'mothroach_burgers')
SWEETS_FILES = ('snack', 'candy', 'lollypop', 'frozen', 'icecream', 'donut', 'cake', 'pie', 'Baked/misc', 'baked_misc',
                'Seasonal')
KEEPSAKE_PREFIXES = (
    'Bedsheet', 'DoubleBedsheet', 'Candle', 'Glowstick', 'Book', 'BoxSoapsAssorted', 'ChristmasCracker', 'CarvedPumpkin',
    'CandyBowl', 'CandyBucket', 'FoodBoxGingerbreadCookies', 'FoodBoxStroopwafels', 'TrickOrTreatBag', 'WitchesCandy',
    'DeskBell', 'LuxuryPen', 'TreasureCoin', 'PaperStickyNoteStackFilled', 'LidSalami', 'NTHandyFlag', 'LGBTQHandyFlag',
    'ClawHandyFlag', 'BlankHandyFlag', 'GoldRing', 'SilverRing', 'Snowball', 'SnowGlobe', 'Snowglobe', 'Dinkystar',
    'Dogtags',
)
# Single items the filters let through but that are no fun, gross, ingredients, or prank-griefy.
ID_SKIP = {
    'BookBase', 'BookRandom', 'ChristmasCrackerHalfLeft', 'ChristmasCrackerHalfRight', 'CandleSmall', 'Error',
    'SpectralLocator', 'SpectralLocatorEmpty', 'SpectralLocatorUnpowered', 'CrayonBoxEmpty', 'MysteryFigureBoxTrash',
    'CluwneHorn', 'CrazyLube', 'CrazyGlue', 'MusicalLungInstrument', 'DrinkLean', 'DrinkHolyWaterFull', 'DrinkSugarJug',
    'DrinkIceJug', 'DrinkCreamCarton', 'DrinkCreamCartonXL', 'DisgustingSweptSoup', 'FoodNoodlesCopy',
    'FoodSoupMystery', 'FoodMealNotASandwich', 'FoodMothSaladBase', 'FoodBreadBunBottom', 'FoodBreadBunTop',
    'FoodTacoShell', 'FoodSushiRice', 'FoodSeaweedSheet', 'FoodNoodlesBoiled', 'FoodRiceBoiled', 'FoodHotdogBun',
    'FoodBreadTwoSlice', 'FoodMealTwoBread', 'FoodFrozenSnowconeBase', 'FoodBakedDogTreat', 'FoodSoyDope',
    'FoodCakeBrain', 'FoodCakeBrainSlice', 'FoodBurgerBrain', 'FoodBurgerAppendix', 'FoodBurgerHuman',
    'FoodMealHotdogHuman', 'FoodBurgerCat', 'FoodBurgerCorgi', 'FoodSoupMonkey', 'FoodBurgerMothRoach',
    'DrinkGlassWhite', 'DrinkNothing', 'DrinkBottleOfNothingFull', 'GlassChoppedNuts', 'FoodBurgerSpell',
}


class Classifier:
    def __init__(self, entities, reagent_groups, categories, specials):
        self.E = entities
        self.RG = reagent_groups
        self.S = specials
        self.hidden = {c for c, d in categories.items() if d.get('hideSpawnMenu')}

    def pickable(self, e):
        """Could RandomGiftSystem ever pick it (not abstract, not hidden from the spawn menu)?"""
        return not e['abstract'] and not (e['categories'] & self.hidden)

    def dull(self, e):
        """Filler, or a food, drink or clothing item that isn't special."""
        return self.S.bloat(e) or not self.S.special(e, self.reagents(e))

    def reject(self, e):
        if e['abstract']:
            return 'abstract'
        comps = e['components']
        if 'Item' not in comps or 'Sprite' not in comps:
            return 'not an item'
        if e['categories'] & self.hidden or 'DoNotMap' in e['categories']:
            return 'hidden'
        clothing = 'Clothing' in comps
        for c in comps:
            if c in BANNED_COMPONENTS or (clothing and c in CLOTHING_BANNED_COMPONENTS):
                return 'component ' + c
            if c in COMPONENT_OK:
                continue
            if c.endswith('OnTrigger') or tokens(c) & BANNED_COMPONENT_WORDS:
                return 'component ' + c
        if tokens(e['id']) & BANNED_ID_TOKENS:
            return 'id'
        if BANNED_NAME.search(' '.join(str(x) for x in (e['name'], e['suffix']) if x)):
            return 'name'
        if any(seg in e['file'] for seg in BANNED_PATHS):
            return 'path'
        mw = comps.get('MeleeWeapon')
        if isinstance(mw, dict):  # anything that hurts more than a slap is not a gift
            dmg = mw.get('damage') or {}
            total = 0.0
            for k in ('types', 'groups'):
                for v in (dmg.get(k) or {}).values():
                    try:
                        total += float(v)
                    except (TypeError, ValueError):
                        pass
            if total > 6:
                return 'melee damage'
        sm = comps.get('ClothingSpeedModifier')
        if isinstance(sm, dict):
            for k in ('walkModifier', 'sprintModifier'):
                try:
                    if float(sm.get(k, 1)) > 1.0:
                        return 'speed boost'
                except (TypeError, ValueError):
                    pass
        ar = comps.get('Armor')
        if isinstance(ar, dict):  # cosmetic token armour (>= 0.9) is fine, real protection is not
            co = (ar.get('modifiers') or {}).get('coefficients') or {}
            try:
                if co and min(float(v) for v in co.values()) < 0.9:
                    return 'armor'
            except (TypeError, ValueError):
                return 'armor'
        return None

    @staticmethod
    def reagents(e):
        s = (e['components'].get('Solution') or {}).get('solution') or {}
        return [r.get('ReagentId') for r in (s.get('reagents') or []) if isinstance(r, dict)]

    def reagents_ok(self, e):
        for r in self.reagents(e):
            if r in REAGENTS_BAD:
                return False
            if r not in REAGENTS_OK and self.RG.get(r) not in REAGENT_GROUPS_OK:
                return False
        return True

    def _category(self, e):
        f, comps, i = e['file'], e['components'], e['id']
        if i.startswith(KEEPSAKE_PREFIXES):
            return 'keepsakes'
        if 'Instrument' in comps:
            return 'instruments'
        if '/Consumable/Drinks/' in f:
            if not self.reagents(e) or not self.reagents_ok(e):
                return None
            if any(x in f for x in ('glasses', 'metamorphic', 'icecream', 'milkshakes')):
                return 'cocktails'
            return 'drinks'
        if '/Consumable/Food/' in f:
            if any(x in f for x in FOOD_FILE_SKIP) or 'Edible' not in comps:
                return None
            if not self.reagents(e) or not self.reagents_ok(e):
                return None
            if re.search(r'Trash|Moldy|Burnt|Raw', i):
                return None
            return 'sweets' if any(x in f for x in SWEETS_FILES) else 'food'
        if f.startswith('_ClawCommand/Seasonal/') and 'Edible' in comps and 'Clothing' not in comps:
            return 'sweets' if self.reagents_ok(e) else None
        if '/Fun/' in f or 'Plushies' in f or 'plushie' in f.lower() or 'toys' in f.lower():
            return 'toys'
        if 'Clothing' in comps:
            slots = comps['Clothing'].get('slots')
            slots = [str(x).upper() for x in (slots if isinstance(slots, list) else [slots] if slots else [])]
            if 'HEAD' in slots:
                return 'hats'
            if 'INNERCLOTHING' in slots:
                return 'uniforms'
            if 'OUTERCLOTHING' in slots:
                return 'outerwear'
            if set(slots) & {'NECK', 'EYES', 'MASK', 'GLOVES', 'FEET', 'EARS', 'BELT', 'BACK', 'SOCKS', 'UNDERWEAR',
                             'UNDERSHIRT', 'UNDERPANTS', 'POCKET'}:
                return 'accessories'
        return None

    def category(self, e):
        i = e['id']
        if i in ID_SKIP or self.reject(e) or self.dull(e):
            return None
        c = self._category(e)
        if c in ('hats', 'uniforms', 'outerwear', 'accessories'):
            if (CLOTHING_SUBSTR.search(i) or CLOTHING_SUBSTR_I.search(i)
                    or {t.lower() for t in tokens(i)} & CLOTHING_TOKENS):
                return None
        elif c in ('food', 'sweets') and re.search(r'Open$|Human|Brain|Appendix|Eyeball|Trash', i):
            return None
        elif c == 'toys' and re.match(r'(Black|White)(Bishop|Knight|Pawn|Queen|Rook|King)$|\w+TabletopPiece$|'
                                      r'Checker(Piece|Crown)', i):
            return None
        elif c == 'keepsakes' and i in ('BookBase', 'BookRandom'):
            return None
        return c


# ----------------------------------------------------------------------------------------------------------- output
# The hand-picked list PresentRandom used before this overhaul, kept as its own bucket.
TABLE_CLASSIC = '''
Bucket JetpackMiniFilled PlushieGhost PlushieBee PlushieRGBee PlushieNuke PlushieRouny PlushieLizard PlushieRainbowLizard
PlushieNar PlushieCarp PlushieMagicarp PlushieHolocarp PlushieRainbowCarp PlushieSlime PlushieSnake PlushieVox
PlushieRatvar PlushieSpaceLizard PlushieSharkBlue PlushieSharkPink PlushieSharkGrey ToyAmongPequeno PlushieDiona
PlushieArachnid PlushieSheep PlushieSpaceSheep ClothingNeckCloakMoth TennisBall ToyMouse ToyAi ToyNuke
ToyFigurinePassenger ToyFigurineGriffin ToyHonk ToyIan ToyMarauder ToyMauler ToyGygax ToyOdysseus ToyFigurineOwlman
ToyDeathRipley ToyPhazon ToyFireRipley ToyReticence ToyRipley ToySeraph ToyDurand ToyFigurineSkeleton FoamBlade
AcousticGuitarInstrument ViolinInstrument TrumpetInstrument ElectricGuitarInstrument AccordionInstrument
HarmonicaInstrument TromboneInstrument FrenchHornInstrument BanjoInstrument SaxophoneInstrument GlockenspielInstrument
RecorderInstrument FluteInstrument ClarinetInstrument CelloInstrument KalimbaInstrument MicrophoneInstrument
BassGuitarInstrument FretlessBassGuitarInstrument OcarinaInstrument PanFluteInstrument SynthesizerInstrument
BagpipeInstrument GunpetInstrument RockGuitarInstrument MusicBoxInstrument ViolaInstrument ClothingNeckCloakTrans
ClothingNeckCloakAdmin Basketball Football BalloonCorgi PonderingOrb Skub ClothingEyesGlassesGarGiga
ClothingEyesGlassesGarOrange ClothingEyesGlassesGar ClothingNeckBling ClothingHeadHelmetCosmonaut
ClothingShoeSlippersDuck ClothingUnderSocksBee ClothingUnderSocksCoder ClothingBeltUtilityFilled WeaponFlareGun
ResearchDisk Machete BaseBallBat CombatKnife FlashlightLantern Spear LidSalami Soap SoapHomemade SoapNT SoapDeluxe
SoapSyndie SoapOmega BedsheetCosmos BedsheetIan FoodBoxDonkpocket FoodBoxDonkpocketSpicy FoodBoxDonkpocketTeriyaki
FoodBoxDonkpocketPizza FoodBoxDonkpocketStonk FoodBoxDonkpocketCarp FoodBoxDonkpocketBerry FoodBoxDonkpocketHonk
FoodBoxDonkpocketMoth ClothingHandsGlovesColorPurple ClothingHandsGlovesColorYellow ClothingHandsGlovesColorYellowBudget
ClothingEyesGlassesSunglasses ClothingHeadHatOutlawHat ClothingHeadHatSantahat ClothingHeadHatUshanka
ClothingHeadHatXmasCrown ClothingHeadHatBunny ClothingHeadHatFlowerWreath FoodPoppy ClothingMaskClown
ClothingOuterCoatGentle ClothingOuterCoatJensen ClothingOuterHoodieBlack ClothingOuterHoodieGrey
ClothingOuterVestWebMerc ClothingShoesFlippers ClothingUniformJumpsuitAncient ClothingUniformJumpsuitDetectiveGrey
ClothingUniformJumpsuitColorMaroon ClothingUniformColorRainbow ClothingUniformJumpskirtColorRainbow
ClothingUniformOveralls ClothingUniformJumpskirtDetectiveGrey ClothingUniformJumpskirtColorMaroon
ClothingUniformJumpskirtJanimaid PersonalAI DiceBag CrayonBox ClothingHeadHatCatEars ClothingHeadHatDogEars ToySword
RevolverCapGun Ash Coal1 MiningDrill CowToolboxFilled ClothingUniformJumpsuitEngineeringHazard Bola GlowstickGreen
GlowstickBlue GlowstickPurple GlowstickRed GlowstickYellow ToyRubberDuck BalloonSyn RGBStaff
'''.split()

# (table suffix, weight, comment). Weights are relative; the classic and toy buckets also pull in existing tables.
TABLE_LAYOUT = [
    ('Classic', 14, 'the original hand-picked present list (minus its ordinary food and clothes)'),
    ('Toys', 20, 'plushies, figurines, games and toys (plus the station-wide AllToysTable)'),
    ('Sweets', 6, 'cakes, pies and desserts that take real work, and a few luxury confections'),
    ('Food', 4, 'elaborate meals: many ingredients or several cooking steps'),
    ('Drinks', 2, 'rare and premium bottles no vending machine sells'),
    ('Cocktails', 3, 'mixed drinks with complicated recipes'),
    ('Hats', 5, 'hats, hoods and wigs no loadout offers'),
    ('Outerwear', 4, 'coats and costume suits no loadout offers'),
    ('Uniforms', 3, 'outfits and dresses no loadout offers'),
    ('Accessories', 4, 'cloaks, mantles, gloves, shoes and masks no loadout offers'),
    ('Instruments', 8, 'handheld instruments'),
    ('Keepsakes', 10, 'nice bedsheets, story books, candles, glowsticks, rings, coins and festive knick-knacks'),
]


def write_yaml(pools, classic, special_goods, bloat):
    lines = [
        '# Claw Command - safe present gift pools, drawn from by PresentRandom (Christmas trees, Santa, festive spawns).',
        '# GENERATED by Tools/generate_present_tables.py - rerun it after adding new items instead of editing by hand.',
        '# Every entry is filtered to be harmless fun: no weapons, antag/admin gear, access, armour, impersonation',
        '# uniforms, harmful reagents, mobs or organs. Food, drinks and clothes only when special (hard to make, rare,',
        '# or not on the loadout menu); filler like single cards, dice and plain bedsheets is left out.',
        '',
        '- type: entityTable',
        '  id: PresentGiftSafeTable',
        '  table: !type:GroupSelector',
        '    children:',
    ]
    for name, weight, comment in TABLE_LAYOUT:
        lines += ['    - !type:NestedSelector # ' + comment,
                  '      tableId: PresentGift%sTable' % name,
                  '      weight: %d' % weight]
    for name, _, comment in TABLE_LAYOUT:
        ids = classic if name == 'Classic' else pools[name.lower()]
        lines += ['', '# %s (%d entries)' % (comment, len(ids)), '- type: entityTable',
                  '  id: PresentGift%sTable' % name, '  table: !type:GroupSelector', '    children:']
        if name == 'Toys':
            lines += ['    - !type:NestedSelector', '      tableId: AllToysTable', '      weight: %d' % max(1, len(ids) // 2)]
        lines += ['    - id: ' + i for i in ids]

    # For the unsafe "any item" / "any entity" presents (RandomGiftSystem).
    lines += ['', '# Unsafe presents (RandomGiftSystem): the special food, drinks and clothes, unsafe ones included (armour,',
              '# antag gear, strong drinks). They get a fixed share of those presents however many there are.',
              '- type: dataset', '  id: PresentGiftSpecialGoods', '  values:']
    lines += ['  - ' + i for i in special_goods]
    lines += ['', '# Unsafe presents (RandomGiftSystem) never contain these: ordinary food, drinks and clothes (easy to make,',
              '# sold in vending machines, on the loadout menu) and filler (single cards, dice, seeds, floor tiles, papers...).',
              '- type: dataset', '  id: PresentGiftLeftOut', '  values:']
    lines += ['  - ' + i for i in bloat]
    with open(OUT, 'w', encoding='utf-8', newline='\n') as fh:
        fh.write('\n'.join(lines) + '\n')


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument('--report', action='store_true', help='print every category for review')
    args = ap.parse_args()

    raw, reagents, categories, other = load_prototypes()
    entities = resolve_entities(raw)
    specials = Specials(entities, other)
    cls = Classifier(entities, resolve_reagent_groups(reagents), categories, specials)

    pools = collections.defaultdict(list)
    for e in entities.values():
        c = cls.category(e)
        if c:
            pools[c].append(e['id'])
    for v in pools.values():
        v.sort()

    missing = [i for i in TABLE_CLASSIC if i not in entities]
    if missing:
        sys.exit('classic table references unknown prototypes: ' + ', '.join(missing))
    classic = [i for i in TABLE_CLASSIC if not cls.dull(entities[i])]

    special_goods, left_out = [], []
    for e in sorted(entities.values(), key=lambda x: x['id']):
        if not cls.pickable(e):
            continue
        if specials.bloat(e) or not specials.special(e, cls.reagents(e)):
            left_out.append(e['id'])
        elif specials.kind(e):
            special_goods.append(e['id'])

    write_yaml(pools, classic, special_goods, left_out)
    total = 0
    for name, weight, _ in TABLE_LAYOUT:
        n = len(classic) if name == 'Classic' else len(pools[name.lower()])
        total += n
        print('%-12s weight %2d  %4d items' % (name, weight, n))
        if args.report and name != 'Classic':
            print('   ' + ' '.join(pools[name.lower()]))
    print('total %d entries -> %s' % (total, os.path.relpath(OUT, ROOT)))
    print('classic kept %d of %d; unsafe presents: %d special goods, %d ordinary goods and filler left out'
          % (len(classic), len(TABLE_CLASSIC), len(special_goods), len(left_out)))


if __name__ == '__main__':
    main()
