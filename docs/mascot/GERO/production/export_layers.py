"""Run from any directory: python export_layers.py (requires cairosvg)."""
from pathlib import Path
import copy
import argparse
import xml.etree.ElementTree as ET
import cairosvg

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[3]
OUT = ROOT / "Assets/Resources/GERO"
NS = "{http://www.w3.org/2000/svg}"
ET.register_namespace("", NS[1:-1])
parser = argparse.ArgumentParser(description="Export GERO vector layers")
parser.add_argument("--size", type=int, choices=(512, 1024), default=512)
parser.add_argument("--output", type=Path, default=OUT)
args = parser.parse_args()
OUT = args.output
source = ET.parse(HERE / "GERO_Master.svg").getroot()
groups = {
    "body": ["body", "horn", "highlight", "belly", "brand-three", "blush-left", "blush-right"],
    "feet": ["foot-left", "foot-right"],
    "arms": ["arm-left", "arm-right"],
    "eyes": ["eye-left", "eye-right", "glint-left", "glint-right"],
    "mouth": ["mouth"],
    "rig_body": ["body", "highlight", "belly", "brand-three", "blush-left", "blush-right"],
    "arm_left": ["arm-left"],
    "arm_right": ["arm-right"],
    "foot_left": ["foot-left"],
    "foot_right": ["foot-right"],
    "crest": ["horn"],
}
OUT.mkdir(parents=True, exist_ok=True)
for name, ids in groups.items():
    root = copy.deepcopy(source)
    rig = root.find(NS + "g")
    for child in list(rig):
        if child.get("id") not in ids:
            rig.remove(child)
    cairosvg.svg2png(bytestring=ET.tostring(root), write_to=str(OUT / (name + ".png")), output_width=args.size, output_height=args.size)
print("Exported", len(groups), "layers to", OUT)

# Alternate faces retain the same canvas and original palette.
def face(name, shapes):
    root = copy.deepcopy(source)
    rig = root.find(NS + "g")
    for child in list(rig):
        rig.remove(child)
    for shape in shapes:
        rig.append(ET.fromstring(shape))
    cairosvg.svg2png(bytestring=ET.tostring(root), write_to=str(OUT / (name + ".png")), output_width=args.size, output_height=args.size)

ink = "#243e37"
def path(d):
    return f'<path xmlns="{NS[1:-1]}" d="{d}" fill="none" stroke="{ink}" stroke-width="4" stroke-linecap="round"/>'
face("eyes_happy", [path("M123 134 Q135 112 147 134"), path("M190 134 Q202 112 214 134")])
face("eyes_sad", [path("M123 132 Q135 140 147 129"), path("M190 129 Q202 140 214 132")])
face("eyes_sleep", [path("M123 132 Q135 143 147 132"), path("M190 132 Q202 143 214 132")])
face("mouth_happy", [f'<path xmlns="{NS[1:-1]}" d="M155 148 Q169 153 183 148 Q169 178 155 148Z" fill="{ink}"/>'])
face("mouth_sad", [path("M158 159 Q169 146 180 159")])
face("mouth_surprise", [f'<ellipse xmlns="{NS[1:-1]}" cx="169" cy="155" rx="8" ry="10" fill="{ink}"/>'])
face("mouth_sleep", [f'<ellipse xmlns="{NS[1:-1]}" cx="169" cy="155" rx="4" ry="5" fill="{ink}"/>'])
