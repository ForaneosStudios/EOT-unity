using System.Collections.Generic;
using UnityEngine;

// A dialogue owns Escape through the end of the frame in which it closes.
public static class DialogueEscapeGate
{
    static readonly HashSet<Object> owners = new HashSet<Object>();
    static int closedFrame = -1;
    public static bool PauseBlocked
    {
        get { owners.RemoveWhere(owner => owner == null); return owners.Count > 0 || closedFrame == Time.frameCount; }
    }
    public static void Block(Object owner) { if (owner != null) owners.Add(owner); }
    public static void Unblock(Object owner) { owners.Remove(owner); closedFrame = Time.frameCount; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { owners.Clear(); closedFrame = -1; }
}
