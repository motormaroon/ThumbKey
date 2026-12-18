using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ThumbKey {
internal sealed class KeySender {
    // x64 INPUT contains a 32-byte union at offset 8.
    [StructLayout(LayoutKind.Explicit, Size=40)]
    struct Input {
        [FieldOffset(0)] internal uint type;
        [FieldOffset(8)] internal ushort vk;
        [FieldOffset(10)] internal ushort scan;
        [FieldOffset(12)] internal uint flags;
    }
    [DllImport("user32.dll")] static extern uint SendInput(uint count, Input[] inputs, int size);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] static extern uint MapVirtualKey(uint vk, uint mode);
    readonly List<Keys> held = new List<Keys>();
    internal bool Held { get { return held.Count != 0; } }
    static Input Make(Keys k, bool up) {
        bool ext = (k >= Keys.PageUp && k <= Keys.Down) || k == Keys.Insert || k == Keys.Delete || k == Keys.Divide;
        return new Input { type=1, vk=(ushort)k, scan=(ushort)MapVirtualKey((uint)k,0),
            flags=(up ? 2u : 0u) | (ext ? 1u : 0u) };
    }
    void Modifier(Keys k) {
        if((GetAsyncKeyState((int)k) & 0x8000)==0) held.Add(k);
    }
    internal void Press(Keys chord) {
        if((chord & Keys.Control)!=0) Modifier(Keys.ControlKey);
        if((chord & Keys.Shift)!=0) Modifier(Keys.ShiftKey);
        if((chord & Keys.Alt)!=0) Modifier(Keys.Menu);
        held.Add(chord & Keys.KeyCode);
        var inputs = held.ConvertAll(k=>Make(k,false)).ToArray();
        int sent = (int)SendInput((uint)inputs.Length,inputs,40);
        if(sent != inputs.Length) {
            held.RemoveRange(sent,held.Count-sent);
            Release();
            throw new InvalidOperationException("Windows blocked the shortcut");
        }
    }
    internal void Release() {
        if(!Held) return;
        var inputs = held.ConvertAll(k=>Make(k,true)).ToArray();
        Array.Reverse(inputs);
        int sent = (int)SendInput((uint)inputs.Length,inputs,40);
        held.RemoveRange(held.Count-sent,sent);
        if(Held) throw new InvalidOperationException("Windows blocked key release");
    }
}
}
