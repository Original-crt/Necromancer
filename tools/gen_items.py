"""
Item catalogue and item icons.

One source of truth: the ITEMS list below. Running this script writes
  assets/sprites/item_icons.png   one 32x32 icon per item (16 per row)
  src/ItemCatalog.g.cs            the catalogue the game reads
  docs/items_catalog.png          a contact sheet of every item (for reviewing)

Icons are drawn in item_icons.py: flat cel-shaded pixel art with a warm dark-brown outline.
It also writes assets/sprites/potion_icons.png (0 health, 1 mana).
Rarity adds a glow and sparkles; GOD items get a rainbow aura (the game adds a moving shimmer on top).
"""
import os

from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
S = 32
OUTLINE = (20, 16, 32, 255)

from item_icons import DRAW, dress, hexc, hsv, potion_icons  # noqa: E402


def hue(h, s=0.8, v=1.0, a=255):
    return hsv(h, s, v, a)


# ----------------------------------------------------------------------------------------------- the catalogue
# stats: H health, M mana, Sp speed, D defense, P power.  powers: ItemPower names with values.
# Budgets: Common 1-2 points, nothing else. Uncommon 3 points or 2 + a small power. Rare 4 + a minor power.
# Epic 6 + a build-defining power. Legendary 8-9 + two strong powers. GOD 13-15 + three or four broken ones.
ITEMS = [
    # ------------------------------------------------ COMMON
    ("moth_robe", "Moth-Eaten Robe", "Robe", "Common", {"H": 1}, {}, "More holes than robe.", dict(cloth="moth", trim="brown", tatters=True, pattern="moths", eyes="none")),
    ("gravedigger_smock", "Gravedigger's Smock", "Robe", "Common", {"H": 1, "D": 1}, {}, "Smells of wet soil and regret.", dict(cloth="soil", trim="sack", hood=False, sash="brown")),
    ("burlap_shroud", "Burlap Shroud", "Robe", "Common", {"D": 1}, {}, "It was a potato sack once.", dict(cloth="sack", trim="brown", tatters=True, eyes="none")),
    ("patched_cerecloth", "Patched Cerecloth", "Robe", "Common", {"Sp": 1}, {}, "Stitched from three other corpses' wrappings.", dict(cloth="white", trim="grey", hood=False, pattern="stripes")),
    ("crooked_stick", "Crooked Stick", "Staff", "Common", {"P": 1}, {}, "You found it. On the ground.", dict(shaft="wood", head="knob", metal="iron")),
    ("rusty_femur", "Rusty Femur", "Staff", "Common", {"P": 2}, {}, "Not rust. Do not ask.", dict(shaft="bone", head="knob", metal="copper", wraps="red")),
    ("shovel_handle", "Bent Shovel Handle", "Staff", "Common", {"M": 1}, {}, "The blade broke off in a very stubborn grave.", dict(shaft="darkwood", head="shovel", metal="iron")),
    ("candle_rod", "Candle Rod", "Staff", "Common", {"P": 1, "M": 1}, {}, "Drips wax on your sleeves.", dict(shaft="wood", head="candle", metal="copper")),
    ("stained_primer", "Water-Stained Primer", "Spellbook", "Common", {"M": 1}, {}, "Chapter one: how to hold a skull.", dict(cover="brown", metal="iron", emblem="skull", corners=False, clasp=False)),
    ("defaced_hymnal", "Defaced Hymnal", "Spellbook", "Common", {"M": 1, "H": 1}, {}, "Someone drew horns on every saint.", dict(cover="white", metal="silver", emblem="cross", clasp=False)),
    ("ledger_of_debts", "Ledger of Debts", "Spellbook", "Common", {"P": 1}, {}, "Everyone in it owes you their life. Literally.", dict(cover="green", metal="copper", emblem="coin", corners=False)),
    ("bad_omens", "Pamphlet of Bad Omens", "Spellbook", "Common", {"M": 2}, {}, "Hand-copied. Badly.", dict(cover="grey", metal="iron", emblem="eye", gem="red", corners=False, clasp=False)),
    ("sackcloth_hood", "Sackcloth Hood", "Mask", "Common", {"D": 1}, {}, "Two eyeholes and a prayer.", dict(shape="sack")),
    ("clay_mask", "Cracked Clay Mask", "Mask", "Common", {"H": 1}, {}, "A child made it. You took it.", dict(shape="tribal", wood="copper", paint="amber", eyes="none")),
    ("rag_blindfold", "Rag Blindfold", "Mask", "Common", {"Sp": 1}, {}, "The dead don't need to look anyway.", dict(shape="blindfold")),
    ("pumpkin_husk", "Pumpkin Husk", "Mask", "Common", {"D": 1, "M": 1}, {}, "Seasonal.", dict(shape="pumpkin")),
    # ------------------------------------------------ UNCOMMON
    ("mourners_habit", "Mourner's Habit", "Robe", "Uncommon", {"H": 2, "D": 1}, {}, "Worn to every funeral you caused.", dict(cloth="black", trim="grey", eyes="none", sash="grey")),
    ("embalmers_apron", "Embalmer's Apron", "Robe", "Uncommon", {"H": 1, "D": 1}, {"Lifesteal": 1}, "The stains are a badge of honour.", dict(cloth="bone", trim="red", hood=False, sash="crimson", clasp=True)),
    ("novice_lich_robe", "Robe of the Novice Lich", "Robe", "Uncommon", {"M": 1, "H": 1}, {"MinionHp": 10}, "One size fits all phylacteries.", dict(cloth="purple", trim="gold", pattern="stars", runes="purple")),
    ("ember_wand", "Yew Wand of Embers", "Staff", "Uncommon", {"P": 2, "M": 1}, {}, "Warm to the touch, like a fresh grave.", dict(shaft="darkwood", head="ember", gem="amber", metal="copper")),
    ("bone_scepter", "Bone Scepter", "Staff", "Uncommon", {"P": 2}, {"CastSpeed": 8}, "Carved from a very important person.", dict(shaft="bone", head="skull", gem="green", metal="bone")),
    ("cursed_crook", "Cursed Shepherd's Crook", "Staff", "Uncommon", {"P": 1, "Sp": 1}, {"MinionDamage": 10}, "The flock follows. The flock is dead.", dict(shaft="wood", head="crescent", metal="iron", gem="purple", wraps="sack")),
    ("almanac_of_moons", "Almanac of Moons", "Spellbook", "Uncommon", {"M": 2, "P": 1}, {}, "Every page is a full moon.", dict(cover="midnight", metal="silver", emblem="moon", gem="blue")),
    ("ossuary_index", "Ossuary Index", "Spellbook", "Uncommon", {"M": 1, "D": 1}, {"CheapRaise": 1}, "Where every bone is kept, alphabetically.", dict(cover="bone", metal="iron", emblem="hand", gem="green")),
    ("mad_monk_notes", "Notebook of a Mad Monk", "Spellbook", "Uncommon", {"M": 1, "P": 1}, {"SoulHunger": 10}, "The margins scream.", dict(cover="brown", metal="copper", emblem="spiral", gem="toxic", ribbons="blood")),
    ("plague_beak", "Plague Doctor's Beak", "Mask", "Uncommon", {"D": 2, "H": 1}, {}, "Stuffed with herbs that do nothing.", dict(shape="plague", mat="black", glass="amber")),
    ("owl_veil", "Owl-Feather Veil", "Mask", "Uncommon", {"Sp": 1, "D": 1}, {"Siphon": 1}, "Sees in the dark. Judges in the dark.", dict(shape="owl", featmat="wood", eyes="amber")),
    ("weeping_saint", "Mask of the Weeping Saint", "Mask", "Uncommon", {"H": 2, "M": 1}, {}, "Her tears never dry.", dict(shape="porcelain", tears="blue")),
    # ------------------------------------------------ RARE
    ("moth_shroud", "Shroud of Whispering Moths", "Robe", "Rare", {"H": 2, "D": 2}, {"MinionSlots": 1}, "A thousand wings that never stop talking.", dict(cloth="moth", trim="bone", pattern="moths", shoulders="feathers", eyes="amber")),
    ("bone_choir", "Vestments of the Bone Choir", "Robe", "Rare", {"H": 2, "Sp": 1, "M": 1}, {"MinionHp": 25}, "Sings in a rattle.", dict(cloth="white", trim="gold", pattern="ribs", clasp=True, eyes="blue")),
    ("grave_soil_cloak", "Cloak of Grave Soil", "Robe", "Rare", {"D": 3, "H": 1}, {"UpkeepCut": 25}, "Shadows sleep well in its folds.", dict(cloth="soil", trim="green", pattern="runes", runes="toxic", tatters=True)),
    ("splintered_ribs", "Wand of Splintered Ribs", "Staff", "Rare", {"P": 3, "Sp": 1}, {"Pierce": 1}, "Every bolt goes clean through.", dict(shaft="bone", head="ribs", gem="red", metal="bone")),
    ("lost_souls_lantern", "Lantern Staff of Lost Souls", "Staff", "Rare", {"P": 2, "M": 2}, {"ReapChance": 8}, "Wandering souls come to the light.", dict(shaft="darkwood", head="lantern", gem="cyan", metal="iron", wraps="grey")),
    ("night_shepherd", "Crook of the Night Shepherd", "Staff", "Rare", {"P": 2, "Sp": 2}, {"MinionDamage": 25}, "Guides the flock to slaughter.", dict(shaft="obsidian", head="crescent", metal="silver", gem="blue")),
    ("codex_of_chains", "Codex of Chains", "Spellbook", "Rare", {"M": 2, "P": 2}, {"CheapRaise": 2}, "Locked for a reason. You unlocked it.", dict(cover="grey", metal="iron", emblem="chains", chains_over=True, gem="red")),
    ("tome_patient_rot", "Tome of Patient Rot", "Spellbook", "Rare", {"M": 3, "H": 1}, {"Poison": 2}, "The pages are softer every day.", dict(cover="green", metal="copper", emblem="tentacle", gem="toxic", ribbons="toxic")),
    ("hollow_psalter", "The Hollow Psalter", "Spellbook", "Rare", {"M": 2, "P": 1, "H": 1}, {"ShadeXp": 25}, "Hymns for things that should not sing.", dict(cover="black", metal="silver", emblem="rune", gem="purple", border=True)),
    ("raven_mask", "Raven Mask", "Mask", "Rare", {"Sp": 2, "D": 2}, {"SwiftDash": 20}, "Gone before the crow caws.", dict(shape="raven", eyes="red")),
    ("porcelain_mourner", "Porcelain Mourner", "Mask", "Rare", {"H": 2, "M": 2}, {"ManaFlow": 1}, "Always weeping. Always calm.", dict(shape="porcelain", tears="purple", cracks=True, lips="5a3a8a")),
    ("drowned_visage", "Visage of the Drowned", "Mask", "Rare", {"D": 2, "H": 2}, {"Siphon": 2}, "Still dripping. Forever.", dict(shape="drowned", eyes="cyan")),
    # ------------------------------------------------ EPIC
    ("ossuary_lord_mantle", "Mantle of the Ossuary Lord", "Robe", "Epic", {"H": 3, "D": 2, "Sp": 1}, {"MinionSlots": 2, "StorageSlots": 6}, "Ten thousand bones answer to its wearer.", dict(cloth="purple", trim="gold", shoulders="bone", clasp=True, pattern="ribs", eyes="purple")),
    ("bursting_graves", "Cerecloth of Bursting Graves", "Robe", "Epic", {"H": 3, "D": 3}, {"DeathNova": 15}, "What falls, explodes.", dict(cloth="crimson", trim="black", pattern="runes", runes="amber", tatters=True, eyes="amber")),
    ("thousand_moths", "Robe of a Thousand Moths", "Robe", "Epic", {"Sp": 3, "H": 3}, {"Frenzy": 20}, "Your shadows move like a swarm.", dict(cloth="moth", trim="gold", pattern="moths", shoulders="wings", eyes="amber")),
    ("pale_reaper", "Scythe-Staff of the Pale Reaper", "Staff", "Epic", {"P": 4, "Sp": 2}, {"Burst": 2}, "Harvest season.", dict(shaft="black", head="scythe", gem="cyan", metal="silver", blade="steel")),
    ("twin_skull_rod", "Twin-Skull Rod", "Staff", "Epic", {"P": 4, "M": 2}, {"ExtraBolt": 1}, "They argue about who casts first. Both do.", dict(shaft="bone", head="twinskull", gem="green", metal="gold")),
    ("hungering_eye", "Staff of the Hungering Eye", "Staff", "Epic", {"P": 3, "M": 3}, {"MinionDamage": 50}, "It watches. It wants.", dict(shaft="bloodwood", head="eye", gem="red", metal="gold", wraps="black")),
    ("gospel_of_rot", "Gospel of Rot", "Spellbook", "Epic", {"M": 3, "P": 3}, {"Contagion": 25}, "Spreads by word of mouth. And bite.", dict(cover="green", metal="gold", emblem="tentacle", gem="toxic", border=True, gemstone=True)),
    ("ritual_of_sacrifice", "Ritual of Sacrifice", "Spellbook", "Epic", {"M": 4, "H": 2}, {"Sacrifice": 1, "DeathNova": 10}, "Press C. Everyone goes boom. They come back.", dict(cover="red", metal="gold", emblem="pentagram", gem="blood", ribbons="blood")),
    ("wailing_host", "Book of the Wailing Host", "Spellbook", "Epic", {"M": 3, "H": 3}, {"MinionSlots": 2, "ShadeXp": 40}, "Open it and the choir begins.", dict(cover="midnight", metal="silver", emblem="hand", gem="purple", border=True, ribbons="purple")),
    ("living_mask", "Mask of the Living", "Mask", "Epic", {"D": 1, "Sp": 1}, {"Disguise": 1}, "A warm face. Not yours.", dict(shape="porcelain", lips="d06070", open=True, eyes="blue")),
    ("leering_demon", "Leering Demon Mask", "Mask", "Epic", {"D": 3, "P": 3}, {"Lifesteal": 3}, "It grins wider with every kill.", dict(shape="demon", mat="red", eyes="amber")),
    ("plague_skull", "Grinning Skull of Plague", "Mask", "Epic", {"D": 2, "H": 2, "Sp": 2}, {"Poison": 5}, "Its laugh is a cough.", dict(shape="skull", mat="jade", eyes="toxic", cracks=True)),
    ("final_breath", "Mask of Final Breath", "Mask", "Epic", {"M": 3, "D": 3}, {"ReapChance": 15}, "Catches the soul on the way out.", dict(shape="half", mat="silver", eyes="cyan", gemforehead="cyan")),
    # ------------------------------------------------ LEGENDARY
    ("endless_legion_shroud", "Shroud of the Endless Legion", "Robe", "Legendary", {"H": 4, "D": 3, "Sp": 2}, {"MinionSlots": 5, "StorageSlots": 15}, "Every thread is a soldier.", dict(cloth="midnight", trim="gold", shoulders="spikes", metal="gold", pattern="runes", runes="blue", clasp=True, chains=True, eyes="blue")),
    ("night_mother_wings", "Wings of the Night Mother", "Robe", "Legendary", {"Sp": 4, "H": 4}, {"SwiftDash": 50, "Frenzy": 40}, "She gave her children wings. And teeth.", dict(cloth="black", trim="crimson", shoulders="wings", pattern="eyes", runes="red", eyes="red")),
    ("gravecaller", "Gravecaller, Staff of the Last Rite", "Staff", "Legendary", {"P": 5, "M": 3}, {"ExtraBolt": 2, "Pierce": 2}, "When it speaks, the cemetery stands.", dict(shaft="obsidian", head="skull", skullmat="gold", gem="green", metal="gold", wraps="purple")),
    ("black_plague_scepter", "The Black Plague Scepter", "Staff", "Legendary", {"P": 4, "M": 4}, {"Poison": 8, "Contagion": 40}, "One sneeze, one army.", dict(shaft="black", head="flame", gem="toxic", metal="obsidian", wraps="green")),
    ("ten_thousand_graves", "Necronomicon of Ten Thousand Graves", "Spellbook", "Legendary", {"M": 5, "P": 3}, {"MinionSlots": 4, "CheapRaise": 5}, "Bound in skin. Inked in grief.", dict(cover="bone", metal="gold", emblem="skull", gem="red", border=True, chains_over=True, ribbons="blood", gemstone=True)),
    ("liber_mortis", "Liber Mortis", "Spellbook", "Legendary", {"M": 4, "H": 4}, {"UpkeepCut": 75, "ShadeXp": 75}, "The book that death reads at night.", dict(cover="black", metal="silver", emblem="hourglass", gem="cyan", blackpages=True, border=True)),
    ("lich_king_crown", "Crown of the Lich-King", "Mask", "Legendary", {"D": 4, "P": 4, "M": 1}, {"MinionDamage": 100, "ManaFlow": 2}, "Heavy is the head. Lighter without the flesh.", dict(shape="lich", eyes="cyan")),
    ("hungering_dark", "Face of the Hungering Dark", "Mask", "Legendary", {"D": 3, "H": 3, "Sp": 3}, {"Lifesteal": 6, "Siphon": 6}, "It eats the light around you.", dict(shape="horned", mat="obsidian", horn="obsidian", eyes="void")),
    # ------------------------------------------------ GOD
    ("thousandfold_host", "Raiment of the Thousandfold Host", "Robe", "God", {"H": 6, "D": 5, "Sp": 4}, {"MinionSlots": 50, "StorageSlots": 60, "MinionHp": 200}, "An army does not follow its wearer. It IS its wearer.", dict(cloth="black", trim="rainbow", shoulders="wings", pattern="host", runes="white", clasp=True, eyes="white", chains=False)),
    ("worldender", "Worldender, the Unmaking Staff", "Staff", "God", {"P": 10, "M": 5}, {"ExtraBolt": 5, "Pierce": 5, "Burst": 5, "CastSpeed": 50}, "The last thing the sun ever saw.", dict(shaft="gold", head="worldender", gem="void", metal="gold", wraps="white")),
    ("codex_infinitum", "The Codex Infinitum", "Spellbook", "God", {"M": 8, "P": 4}, {"Contagion": 90, "ShadeXp": 300, "UpkeepCut": 100}, "Every death it has ever witnessed, written down. It never ends.", dict(cover="gold", metal="white", emblem="infinity", gem="white", border=True, gemstone=True, ribbons="pink")),
    ("dead_god_visage", "Visage of the Dead God", "Mask", "God", {"D": 6, "H": 6, "Sp": 3}, {"EternalVeil": 1, "MinionDamage": 300, "ManaFlow": 6, "Lifesteal": 10}, "A god died. You wear what was left.", dict(shape="deadgod")),
]

STAT = {"H": "Health", "M": "Mana", "Sp": "Speed", "D": "Defense", "P": "Power"}
RAR_COLOR = {"Common": "b6aec6", "Uncommon": "7cd67c", "Rare": "6fb4ff", "Epic": "c58bff", "Legendary": "ffb347", "God": "ffffff"}


def build():
    cols = 16
    rows = (len(ITEMS) + cols - 1) // cols
    atlas = Image.new("RGBA", (cols * S, rows * S), (0, 0, 0, 0))
    icons = []
    for i, it in enumerate(ITEMS):
        _id, name, slot, rarity, stats, powers, flavor, params = it
        img = DRAW[slot](params)
        img = dress(img, rarity, i * 7919 + 13)
        atlas.alpha_composite(img, ((i % cols) * S, (i // cols) * S))
        icons.append(img)
    atlas.save(os.path.join(ROOT, "assets", "sprites", "item_icons.png"))
    potion_icons().save(os.path.join(ROOT, "assets", "sprites", "potion_icons.png"))  # 0 health, 1 mana

    # C# catalogue
    def cs(s):
        return s.replace("\\", "\\\\").replace('"', '\\"')
    lines = [
        "// <auto-generated> by tools/gen_items.py. Edit the ITEMS list there and rerun it; do not edit by hand.",
        "namespace Necromancer;",
        "",
        "public static partial class ItemCatalog",
        "{",
        "    public static readonly ItemDef[] All =",
        "    {",
    ]
    for i, (_id, name, slot, rarity, stats, powers, flavor, params) in enumerate(ITEMS):
        st = ", ".join(f"(Stat.{STAT[k]}, {v})" for k, v in stats.items())
        pw = ", ".join(f"(ItemPower.{k}, {v})" for k, v in powers.items())
        lines.append(f'        new("{_id}", "{cs(name)}", ItemSlot.{slot}, Rarity.{rarity}, {i}, "{cs(flavor)}",')
        lines.append(f"            new (Stat, int)[] {{ {st} }}, new (ItemPower, int)[] {{ {pw} }}),")
    lines += ["    };", "}", ""]
    with open(os.path.join(ROOT, "src", "ItemCatalog.g.cs"), "w") as f:
        f.write("\n".join(lines))

    # contact sheet: every item at 3x with its name, rarity and stats
    scale = 3
    cw, ch = 300, 112
    sheet_cols = 4
    sheet_rows = (len(ITEMS) + sheet_cols - 1) // sheet_cols
    sheet = Image.new("RGBA", (sheet_cols * cw, sheet_rows * ch + 40), hexc("120e1a"))
    d = ImageDraw.Draw(sheet)
    try:
        font = ImageFont.truetype(os.path.join(ROOT, "assets", "fonts", "m5x7.ttf"), 16)
    except Exception:
        font = ImageFont.load_default()
    d.text((10, 8), f"Necromancer item catalogue ({len(ITEMS)} items)", fill=hexc("7cff6b"), font=font)
    for i, (it, img) in enumerate(zip(ITEMS, icons)):
        _id, name, slot, rarity, stats, powers, flavor, params = it
        x, y = (i % sheet_cols) * cw + 8, (i // sheet_cols) * ch + 40
        bg = hexc("1b1526")
        d.rectangle((x, y, x + 32 * scale + 8, y + 32 * scale + 8), fill=bg, outline=hexc(RAR_COLOR[rarity]))
        sheet.alpha_composite(img.resize((32 * scale, 32 * scale), Image.NEAREST), (x + 4, y + 4))
        col = hexc(RAR_COLOR[rarity]) if rarity != "God" else hue(i * 0.13, 0.5, 1.0)
        tx = x + 32 * scale + 16
        d.text((tx, y), name if len(name) < 26 else name[:25] + ".", fill=col, font=font)
        d.text((tx, y + 16), f"{'GOD' if rarity == 'God' else rarity} {slot}", fill=hexc("9a8fb0"), font=font)
        st = "  ".join(f"+{v} {STAT[k]}" for k, v in stats.items())
        d.text((tx, y + 32), st[:30], fill=hexc("e6dfc8"), font=font)
        for j, (k, v) in enumerate(list(powers.items())[:3]):
            d.text((tx, y + 48 + j * 14), f"{k} {v}"[:30], fill=hexc("8aa0ff"), font=font)
    sheet.save(os.path.join(ROOT, "docs", "items_catalog.png"))
    print(f"{len(ITEMS)} items: icons, catalogue and contact sheet written")


if __name__ == "__main__":
    build()
