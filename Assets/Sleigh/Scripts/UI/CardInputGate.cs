using UnityEngine;

namespace Sleigh
{
    // The screen cover still blocks inventory, consumables, power and turn controls
    // while resolving a play. Only the hand and an explicit target may pass through.
    public sealed class CardInputGate : MonoBehaviour, ICanvasRaycastFilter
    {
        public GameRoot owner;
        public bool IsRaycastLocationValid(Vector2 position, Camera camera)
            => !owner || !owner.AcceptCardPointer(position);
    }
}
