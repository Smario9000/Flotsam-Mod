# Rectangular Wood Plazas • 0.0.2.0

**Save compatibility.** This DLL adds custom references to saves. Use a disposable copy of a community and keep your original backed up. Removing the DLL or downgrading may prevent the copy from loading. Restore the pre-test save to roll back.

## Design

One arrow leads north from **Simple Decorations** to **Rectangular Wood Plazas**. Finish the parent first, then research the new node once to unlock all ten designs in Walkables. The existing square plazas keep their original unlocks.

| Width | Available lengths |
|---|---|
| 1 | 2, 3, 4, 5 |
| 2 | 3, 4, 5 |
| 3 | 4, 5 |
| 4 | 5 |

Use normal building rotation for the reverse direction. Each rectangle has its own local grid. The native placement rules still apply, including allowed decoration types, space, occupied cells and construction state. Two adjacent grids cannot support one decoration across their seam.

**Costs.** Research costs 5 Knowledge. A 2×5 uses the 5×5 template with 2/5 of each material quantity rounded up, 2/5 of its weight and a rounded attractiveness score. The same rule applies to the other sizes. The mod reuses native art and icons. Hover for dimensions. English names are provisional.

## Shortest useful test

1. With the game closed, back up the mod profile and DLL. Install only this build using the [guide](../GUIDE.md#install-on-windows). Check MelonLoader/Latest.log for “Registered Rectangular Wood Plazas”. If registration fails, exit without saving and keep the “Plaza candidate” and error lines.
2. On a test copy verify the new node sits above Simple Decorations. Check that the ten entries stay hidden after finishing only the parent. Start, cancel and finish the new research. Inspect all ten tooltips.
3. Build two 1×2 plazas end to end. Put a compatible 1×2 decoration entirely on the first one. Remove it. Try to put it across the join. Check that no preview or accepted placement spans both. Repeat with two plazas side by side and a rotated item.
4. Test rotating a 2×5, walking across its ends, filling slots at opposite corners, blocking overlap, and removing a decoration. Check the art, click target, pathfinding, build costs and grid agree. Check that square plazas still behave normally.
5. Save to a new test slot with a decorated rectangle, restart, reload, verify the research and occupants, then dismantle it. Never overwrite the original with this test.
