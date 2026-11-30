using System.Collections.Generic;
using UnityEngine;

// Anything besides the Ghouls that should scare the player derives from this,
// and the FearDirector picks it up automatically.
public abstract class FearSource : MonoBehaviour
{
    public static readonly List<FearSource> All = new List<FearSource>();

    protected virtual void OnEnable() { All.Add(this); }
    protected virtual void OnDisable() { All.Remove(this); }

    // How scary this source is right now for a player at this position (0-1).
    public abstract float FearFor(Vector3 playerPosition);
}
