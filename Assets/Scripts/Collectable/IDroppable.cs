using UnityEngine;

public enum DropTrigger
{
    OnDeath,
    OnAbsorb,
    Both
}

public interface IDroppable
{
    DropTrigger TriggerMode { get; }
    void ExecuteDrop(Vector3 dropPosition, GameObject collector);
}