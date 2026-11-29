using System;
using UnityEngine;
using UnityEngine.InputSystem;

public static class GameBindings
{
    public enum Action
    {
        Forward, Backward, Left, Right, Jump, Sprint, Sword, Target, ZoomIn, ZoomOut,
        Slot1, Slot2, Slot3, Slot4, Slot5, Slot6, Slot7, Slot8, Character, Inventory, Interact
    }

    [Flags]
    public enum Modifier { None = 0, Shift = 1, Ctrl = 2, Alt = 4, System = 8 }

    [Serializable]
    public struct Binding
    {
        public Key key;
        public Modifier modifier;
        public int wheel;

        public Binding(Key key, Modifier modifier = Modifier.None, int wheel = 0)
        {
            this.key = key;
            this.modifier = modifier;
            this.wheel = wheel;
        }
    }

    [Serializable]
    private sealed class SavedBindings
    {
        public Binding[] values;
    }

    private const string PreferenceKey = "Gameplay.Bindings.v1";
    private static readonly Binding[] Defaults =
    {
        new(Key.W), new(Key.S), new(Key.A), new(Key.D), new(Key.Space), new(Key.LeftShift),
        new(Key.Z), new(Key.Tab), new(Key.None, wheel: 1), new(Key.None, wheel: -1),
        new(Key.Digit1), new(Key.Digit2), new(Key.Digit3), new(Key.Digit4),
        new(Key.Digit5), new(Key.Digit6), new(Key.Digit7), new(Key.Digit8), new(Key.P), new(Key.B), new(Key.F)
    };

    private static Binding[] bindings;
    private static int inputFrame = -1;
    private static Modifier heldModifiers;
    private static Modifier pressedModifiers;
    private static Modifier usedModifiers;
    private static Modifier releasedModifiers;

    public static event System.Action Changed;
    public static Action Slot(int index) => (Action)((int)Action.Slot1 + index);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Initialize()
    {
        bindings = null;
        inputFrame = -1;
        heldModifiers = pressedModifiers = usedModifiers = releasedModifiers = Modifier.None;
        Changed = null;
    }

    public static Binding Get(Action action)
    {
        if (bindings == null)
        {
            bindings = (Binding[])Defaults.Clone();
            if (PlayerPrefs.HasKey(PreferenceKey))
            {
                try
                {
                    var saved = JsonUtility.FromJson<SavedBindings>(PlayerPrefs.GetString(PreferenceKey));
                    if (saved?.values?.Length == Defaults.Length && Array.TrueForAll(saved.values, IsValid))
                        bindings = saved.values;
                    else if (saved?.values is { Length: >= (int)Action.Character } oldBindings &&
                        oldBindings.Length < Defaults.Length && Array.TrueForAll(oldBindings, IsValid))
                    {
                        Array.Copy(saved.values, bindings, saved.values.Length);
                        for (int i = saved.values.Length; i < Defaults.Length; i++)
                        {
                            Key key = Defaults[i].key;
                            foreach (var modifier in new[] { Modifier.None, Modifier.Shift, Modifier.Ctrl, Modifier.Alt })
                            {
                                if (Array.Exists(saved.values, other => other.key == key && other.modifier == modifier))
                                    continue;
                                bindings[i] = new Binding(key, modifier);
                                break;
                            }
                        }
                    }
                }
                catch (ArgumentException)
                {
                    // An unreadable preference falls back to the original controls.
                }
            }
        }

        return bindings[(int)action];
    }

    public static bool TrySet(Action action, Binding binding)
    {
        Get(action);
        if (!IsValid(binding))
            return false;

        binding.key = Normalize(binding.key);
        int occupied = Array.FindIndex(bindings, other =>
            Normalize(other.key) == binding.key && other.modifier == binding.modifier && other.wheel == binding.wheel);
        if (occupied >= 0 && occupied != (int)action)
            return false;
        bindings[(int)action] = binding;
        Save();
        return true;
    }

    public static void Reset()
    {
        bindings = (Binding[])Defaults.Clone();
        Save();
    }

    public static string Label(Action action) => Label(Get(action));

    private static string Label(Binding binding)
    {
        if (binding.wheel != 0)
            return binding.wheel > 0 ? "Wheel Up" : "Wheel Down";

        // Key names refer to physical keys and do not depend on the active keyboard layout.
        string key = Normalize(binding.key) switch
        {
            Key.LeftShift => "Shift",
            Key.LeftCtrl => "Ctrl",
            Key.LeftAlt => "Alt",
            >= Key.Digit1 and <= Key.Digit0 => binding.key.ToString().Substring(5),
            _ => binding.key.ToString()
        };
        return binding.modifier == Modifier.None ? key : $"{binding.modifier} + {key}";
    }

    public static bool Held(Action action) => Read(action, false);
    public static bool Pressed(Action action) => Read(action, true);

    public static void ConsumeShift() => usedModifiers |= heldModifiers & Modifier.Shift;

    private static bool Read(Action action, bool pressed)
    {
        Binding binding = Get(action);
        RefreshInput();
        if (binding.wheel != 0)
            return pressed && Mouse.current != null &&
                Mouse.current.scroll.ReadValue().y * binding.wheel > 0f;

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return false;

        Modifier standalone = ModifierFor(binding.key);
        if (standalone != Modifier.None)
        {
            if (!pressed)
                return (heldModifiers & ~usedModifiers & standalone) != 0;

            // A modifier that also starts a chord can only be a standalone press on release.
            Modifier trigger = Array.Exists(bindings, other => other.modifier == standalone)
                ? releasedModifiers
                : pressedModifiers & ~usedModifiers;
            return (trigger & standalone) != 0;
        }

        if (binding.modifier != heldModifiers)
        {
            // Keep the plain key available unless a configured chord owns the combination.
            if ((heldModifiers & Modifier.System) != 0 || binding.modifier != Modifier.None ||
                Array.Exists(bindings, other => other.key == binding.key && other.modifier == heldModifiers))
                return false;
        }

        var key = keyboard[binding.key];
        return pressed ? key.wasPressedThisFrame : key.isPressed;
    }

    public static void RefreshInput()
    {
        if (Time.frameCount == inputFrame)
            return;
        inputFrame = Time.frameCount;

        Keyboard keyboard = Keyboard.current;
        Modifier current = Modifier.None;
        if (keyboard != null)
        {
            if (keyboard.shiftKey.isPressed) current |= Modifier.Shift;
            if (keyboard.ctrlKey.isPressed) current |= Modifier.Ctrl;
            if (keyboard.altKey.isPressed) current |= Modifier.Alt;
            if (keyboard.leftMetaKey.isPressed || keyboard.rightMetaKey.isPressed) current |= Modifier.System;
        }

        if (current != Modifier.None)
        {
            if (!IsSingleModifier(current))
                usedModifiers |= current;

            if (keyboard != null)
            {
                foreach (var key in keyboard.allKeys)
                {
                    if (ModifierFor(key.keyCode) != Modifier.None || !key.wasPressedThisFrame)
                        continue;
                    if (GameMenu.IsOpen || (bindings != null &&
                        Array.Exists(bindings, binding => binding.key == key.keyCode && binding.modifier == current)))
                        usedModifiers |= current;
                }
            }
        }

        pressedModifiers = current & ~heldModifiers;
        releasedModifiers = heldModifiers & ~current & ~usedModifiers;
        usedModifiers &= current;
        heldModifiers = current;
    }

    public static bool TryReadNewBinding(out Binding binding)
    {
        RefreshInput();
        var keyboard = Keyboard.current;
        if (keyboard != null && (heldModifiers == Modifier.None || IsSingleModifier(heldModifiers)))
        {
            foreach (var key in keyboard.allKeys)
            {
                if (!key.wasPressedThisFrame || ModifierFor(key.keyCode) != Modifier.None || key.keyCode == Key.Escape)
                    continue;
                binding = new Binding(key.keyCode, heldModifiers);
                return true;
            }
        }

        if (IsSingleModifier(releasedModifiers))
        {
            Key key = releasedModifiers == Modifier.Shift ? Key.LeftShift :
                releasedModifiers == Modifier.Ctrl ? Key.LeftCtrl : Key.LeftAlt;
            binding = new Binding(key);
            return true;
        }

        binding = default;
        return false;
    }

    private static bool IsValid(Binding binding)
    {
        if (binding.wheel != 0)
            return (binding.wheel == 1 || binding.wheel == -1) && binding.key == Key.None &&
                binding.modifier == Modifier.None;

        if (binding.key == Key.None || binding.key == Key.Escape || !Enum.IsDefined(typeof(Key), binding.key))
            return false;
        Modifier primary = ModifierFor(binding.key);
        return primary != Modifier.System && (binding.modifier == Modifier.None ||
            (primary == Modifier.None && IsSingleModifier(binding.modifier)));
    }

    private static bool IsSingleModifier(Modifier modifier) =>
        modifier == Modifier.Shift || modifier == Modifier.Ctrl || modifier == Modifier.Alt;

    private static Key Normalize(Key key) => key switch
    {
        Key.RightShift => Key.LeftShift,
        Key.RightCtrl => Key.LeftCtrl,
        Key.RightAlt => Key.LeftAlt,
        _ => key
    };

    private static Modifier ModifierFor(Key key) => Normalize(key) switch
    {
        Key.LeftShift => Modifier.Shift,
        Key.LeftCtrl => Modifier.Ctrl,
        Key.LeftAlt => Modifier.Alt,
        Key.LeftMeta or Key.RightMeta => Modifier.System,
        _ => Modifier.None
    };

    private static void Save()
    {
        PlayerPrefs.SetString(PreferenceKey, JsonUtility.ToJson(new SavedBindings { values = bindings }));
        PlayerPrefs.Save();
        Changed?.Invoke();
    }
}
