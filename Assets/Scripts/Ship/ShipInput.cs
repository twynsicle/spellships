using System;
using UnityEngine;

namespace Spellships.Ship
{
    /// <summary>A single frame of ship steering input.</summary>
    public readonly struct ShipInputState
    {
        /// <summary>Forward/back throttle in [-1, 1] (W = +1, S = -1).</summary>
        public readonly float Throttle;

        /// <summary>Turn in [-1, 1] (D = +1, A = -1).</summary>
        public readonly float Turn;

        public ShipInputState(float throttle, float turn)
        {
            Throttle = throttle;
            Turn = turn;
        }
    }

    /// <summary>
    /// Maps the Input System "Move" vector to ship steering. Kept as a pure static
    /// method so the mapping can be unit tested without an input device.
    /// </summary>
    public static class ShipInput
    {
        public static ShipInputState FromMove(Vector2 move)
        {
            return new ShipInputState(move.y, move.x);
        }
    }

    /// <summary>
    /// Owns the generated <see cref="InputSystem_Actions"/> instance and reads the
    /// current steering input. Disposable so the action asset is cleaned up when
    /// the ship despawns.
    /// </summary>
    public sealed class ShipInputReader : IDisposable
    {
        private readonly InputSystem_Actions actions;

        public ShipInputReader()
        {
            actions = new InputSystem_Actions();
            actions.Player.Enable();
        }

        public ShipInputState Read()
        {
            return ShipInput.FromMove(actions.Player.Move.ReadValue<Vector2>());
        }

        public void Dispose()
        {
            actions.Player.Disable();
            actions.Dispose();
        }
    }
}
