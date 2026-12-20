"""Check or refresh the project-local frontend guides."""

import sys
from pathlib import Path

SKILL = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(SKILL.parents[2] / "scripts"))
from skill_maps import main

if __name__ == "__main__":
    main("frontend", SKILL)
