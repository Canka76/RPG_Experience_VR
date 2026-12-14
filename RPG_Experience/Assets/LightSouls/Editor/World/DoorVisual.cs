using System.Collections.Generic;
using LightSouls.World;
using UnityEngine;

namespace LightSouls.EditorTools
{
    /// <summary>
    /// K12.1 – Result of building a transition door's look (<see cref="PlaceholderDoorBuilder"/> or
    /// <see cref="CastleDoorBuilder"/>): the closed door leaves' bounds in door-root space (used to size the trigger) and
    /// the <see cref="DoorSwing"/>s to open when the door opens.
    /// </summary>
    internal readonly struct DoorVisual
    {
        public DoorVisual(Bounds opening, IReadOnlyList<DoorSwing> swings)
        {
            Opening = opening;
            Swings = swings;
        }

        /// <summary>Doorway covered by the closed leaves, in door-root space (floor at y = 0, player on the -Z side).</summary>
        public Bounds Opening { get; }

        public IReadOnlyList<DoorSwing> Swings { get; }
    }
}
