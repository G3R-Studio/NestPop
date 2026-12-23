"""Run from any directory: python export_layers.py (requires cairosvg)."""
from pathlib import Path
import copy
import xml.etree.ElementTree as ET
import cairosvg

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[3]
OUT = ROOT / "Assets/Resources/GERO"
NS = "{http://www.w3.org/2000/svg}"
ET.register_namespace("", NS[1:-1])
source = ET.parse(HERE / "GERO_Master.svg").getroot()
groups = {
    "body": ["body", "horn", "highlight", "belly", "brand-three", "blush-left", "blush-right"],
    "feet": ["foot-left", "foot-right"],
    "arms": ["arm-left", "arm-right"],
    "eyes": ["eye-left", "eye-right", "glint-left", "glint-right"],
    "mouth": ["mouth"],
}
OUT.mkdir(parents=True, exist_ok=True)
for name, ids in groups.items():
    root = copy.deepcopy(source)
    rig = root.find(NS + "g")
    for child in list(rig):
        if child.get("id") not in ids:
            rig.remove(child)
    cairosvg.svg2png(bytestring=ET.tostring(root), write_to=str(OUT / (name + ".png")), output_width=512, output_height=512)
print("Exported", len(groups), "layers to", OUT)
