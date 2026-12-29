# FlotsamMod 0.0.2.0 roadmap

[Release 0.0.2.0](README.md) introduces rectangular Wood Plazas.

## Included in 0.0.2.0

- **Remember explored islands per save.** Keep names, positions, inspection status, remaining tasks, salvage and required tools through reloads and mod updates. Prefer a journal inside the save and fall back to a matching external record. Loading an older save should restore what you knew then. The game handles gray completed landmarks. The mod supplies the hover details.
- **Find crew at sea.** Keep the town clear of crew markers. Show each occupied fishing or salvage boat with a crew count. Hover to see names, captain and distance from the Townheart. Keep distant trips visible at the compass edge and clear markers when the boat docks.
- **Build rectangular Wood Plazas.** A new research node above Simple Decorations unlocks ten sizes from 1×2 through 4×5. Decorations must fit entirely on one plaza. [Design and test cases](docs/PLAZAS.md)

## How the first item should fit

| Area | What we will check |
|---|---|
| Research | Prerequisites, specialists, Knowledge cost, progress, unlock cards and cancellation |
| Building | Categories, affordability, placement, grid snapping, deliveries and actual construction |
| Production | Orders, hauling, storage filters, output limits and recovery when space opens |
| Crew | Duties, expertise, inventory, morale, housing and rest |
| Exploration | Scouting, inspection, tools, partial salvage and completion |
| Travel | Remapped controls, range, battery drain and native restart behavior |
| Upgrades | Materials, demolition, returns and blocked storage |
| Power | Grid links, demand, efficiency, charge and reconnection |
| Feedback | Hover explanations, warnings, day reports and night transitions |

## Follow-up ideas

- Improve contrast in the debug menu.
- Evaluate two five-design research nodes using the Simple Decorations icon and 5 Knowledge each. Preserve unlocks in existing saves.
- Continue testing navigation around decorations, three to five towers, live detection and coasting changes, and invalid inputs.
