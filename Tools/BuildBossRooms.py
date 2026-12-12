"""Rebuild boss room references using the shipped MiniatureWorld textures."""
import BuildWhisperingGraveyard as unity

ROOT = unity.ROOT
ART = ROOT / "Assets/RaidPartyManager/Art"
TARGET = ART / "BossRooms"
SCRIPT = ROOT / "Assets/RaidPartyManager/Presentation/BossRoomArt.cs"

# Left and right floor marks (across, upstage, height), floor repeat in metres,
# front bar, rim, low haze and haze height.
ROOMS = [
    ("BlockadeAdmiral", "封锁线总炮台", (.20,.65,2.00),(.80,.81,3.15),(4.2,1.7),
     (1.17,.91,.71,-5),(.76,.83,.96,-.6),(.46,.45,.41,.053),1.1),
    ("DrownedLanternRay", "沉灯船腹", (.16,.77,3.55),(.82,.63,2.55),(3.0,1.8),
     (.72,1.02,1.18,4.3),(.36,.95,1.24,-1),(.13,.42,.51,.110),1.9),
    ("NamelessKing", "削名王座", (.22,.82,3.35),(.85,.66,2.55),(4.0,3.6),
     (1.10,1.03,.83,4.5),(.63,.69,.87,-1),(.30,.29,.33,.066),.8),
    ("SepulchralMatron", "守夜圣龛", (.19,.65,2.85),(.78,.82,2.35),(3.1,3.1),
     (.83,1.07,1.06,-3.6),(.90,.73,1.05,-.8),(.36,.43,.46,.069),1.3),
    ("RoyalEngine", "御用终点站", (.17,.81,3.45),(.84,.68,2.75),(4.8,2.3),
     (1.18,1.01,.79,-4.4),(.70,.90,.90,-.6),(.43,.41,.35,.048),1.5),
    ("AstralGovernor", "子午星仪厅", (.20,.70,2.62),(.83,.84,3.2),(4.9,4.9),
     (.87,.91,1.18,3.8),(.87,.72,1.22,-1.4),(.25,.28,.47,.048),1.5),
    ("CrucibleRegent", "熔心御铸厅", (.20,.81,2.62),(.83,.66,3.3),(3.5,3.5),
     (1.16,.87,.70,-4),(.97,.63,.45,-.8),(.41,.29,.23,.063),1.0)
]


def vector(v):
    return "{"+", ".join(f"{k}: {n}" for k,n in zip("xyzw",v))+"}"


def build():
    library = TARGET / "Resources/BossRooms"
    unity.folder(library)
    header = (ART / "BattleStage/BattleStageArt.asset").read_text().split("  m_Script:")[0]
    for boss, name, left, right, tile, key, rim, mist, height in ROOMS:
        room = "Enemy" + boss
        asset = library / (room + ".asset")
        textures = {
            "backdrop": unity.miniature_ref("Sky", room),
            "floor": unity.miniature_ref("Set", room + "-Floor"),
            "leftWing": unity.miniature_ref("Set", room + "-Left"),
            "rightWing": unity.miniature_ref("Set", room + "-Right"),
        }
        marks = dict(leftMark=left, rightMark=right, floorTile=tile, keyLight=key, rimLight=rim, mist=mist)
        asset.write_text(
            header + "  m_Script: " + unity.ref(SCRIPT, 11500000, 3) + "\n  m_Name: " + room +
            "\n  m_EditorClassIdentifier: \n  roomName: " + name + "\n" +
            "".join(f"  {k}: {v}\n" for k, v in textures.items()) +
            "".join(f"  {k}: {vector(v)}\n" for k, v in marks.items()) +
            f"  mistHeight: {height}\n")
        unity.meta(asset, "asset")


if __name__ == "__main__":
    build()
