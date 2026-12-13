using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OniSmartPriorities
{
    /// <summary>
    /// Marks the solid cells covering entombed buildings ("Sepolture" diagnostic) for digging.
    /// </summary>
    internal static class EntombedDigController
    {
        private const int CheckEveryTicks = 5;
        private const int MaxNewDigsPerCheck = 20;
        private static int ticks;

        public static void Reset()
        {
            ticks = 0;
        }

        public static void Tick(SmartPrioritiesConfig config)
        {
            if (config == null || !config.DigEntombedBuildings || ++ticks < CheckEveryTicks)
            {
                return;
            }

            ticks = 0;
            if (DigTool.Instance == null)
            {
                return;
            }

            try
            {
                var placed = 0;
                foreach (var building in Components.EntombedBuildings.Items.ToList())
                {
                    if (building == null
                        || building.IsNullOrDestroyed()
                        || !building.HasTag(GameTags.Entombed))
                    {
                        continue;
                    }

                    var area = building.GetComponent<OccupyArea>();
                    if (area == null)
                    {
                        continue;
                    }

                    foreach (var cell in OccupiedCells(area))
                    {
                        if (placed >= MaxNewDigsPerCheck)
                        {
                            return;
                        }

                        // Solo terreno solido non costruito, e solo se nessuno ga già ordinà de scavar.
                        if (!Grid.IsValidCell(cell)
                            || !Grid.Solid[cell]
                            || Grid.Foundation[cell]
                            || Grid.Objects[cell, 7] != null)
                        {
                            continue;
                        }

                        if (DigTool.PlaceDig(cell) != null)
                        {
                            placed++;
                        }
                    }
                }

                if (placed > 0)
                {
                    Debug.Log($"[Smart Priorities] Marked {placed} cell(s) to dig out entombed buildings.");
                }
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Smart Priorities] Entombed dig failed: {exception}");
            }
        }

        private static IEnumerable<int> OccupiedCells(OccupyArea area)
        {
            var origin = Grid.PosToCell(area.gameObject);
            var cells = new List<int>();
            foreach (var offset in area.OccupiedCellsOffsets)
            {
                var cell = Grid.OffsetCell(origin, offset);
                if (Grid.IsValidCell(cell))
                {
                    cells.Add(cell);
                }
            }

            return cells;
        }
    }
}
