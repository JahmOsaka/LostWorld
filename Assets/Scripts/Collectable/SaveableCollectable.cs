using UnityEngine;

public abstract class SaveableCollectable : MonoBehaviour
{
    [Header("Save System")]
    public string collectableID;
    public bool IsCollected { get; protected set; }

    protected void MarkCollected()
    {
        IsCollected = true;
        gameObject.SetActive(false);
    }

    public virtual void SetCollectedImmediate()
    {
        IsCollected = true;
        gameObject.SetActive(false);
    }

    public virtual void ResetCollectable()
    {
        IsCollected = false;
        gameObject.SetActive(true);
    }

    [ContextMenu("Generate Collectable ID")]
    private void GenerateCollectableID()
    {
        string sceneName = gameObject.scene.name;
        string shortGuid = System.Guid.NewGuid().ToString("N").Substring(0, 6).ToUpper();
        collectableID = $"{sceneName}_{GetType().Name}_{shortGuid}";
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }
}