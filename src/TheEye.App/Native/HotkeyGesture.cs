using System.Windows.Input;

namespace TheEye.Native;

[Flags]
internal enum HotkeyModifiers
{
    None = 0,
    Control = 1,
    Alt = 2,
    Shift = 4,
    Windows = 8
}

internal sealed record HotkeyGesture(int VirtualKey, HotkeyModifiers Modifiers, string DisplayText)
{
    internal static HotkeyGesture Parse(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new FormatException("The shortcut cannot be empty.");
        }

        var parts = value.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var modifiers = HotkeyModifiers.None;
        string? keyName = null;

        foreach (var part in parts)
        {
            switch (part.ToUpperInvariant())
            {
                case "CTRL":
                case "CONTROL":
                    modifiers |= HotkeyModifiers.Control;
                    break;
                case "ALT":
                    modifiers |= HotkeyModifiers.Alt;
                    break;
                case "SHIFT":
                    modifiers |= HotkeyModifiers.Shift;
                    break;
                case "WIN":
                case "WINDOWS":
                    modifiers |= HotkeyModifiers.Windows;
                    break;
                default:
                    if (keyName is not null)
                    {
                        throw new FormatException("A shortcut can contain only one primary key.");
                    }

                    keyName = part;
                    break;
            }
        }

        if (keyName is null)
        {
            throw new FormatException("The shortcut must contain a primary key.");
        }

        var converter = new KeyConverter();
        if (converter.ConvertFromInvariantString(keyName) is not Key key ||
            key is Key.None or Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or
                Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
        {
            throw new FormatException($"'{keyName}' is not a valid key.");
        }

        var virtualKey = KeyInterop.VirtualKeyFromKey(key);
        if (virtualKey == 0)
        {
            throw new FormatException($"'{keyName}' could not be converted to a Windows virtual key.");
        }

        var displayParts = new List<string>();
        if (modifiers.HasFlag(HotkeyModifiers.Control)) displayParts.Add("Ctrl");
        if (modifiers.HasFlag(HotkeyModifiers.Alt)) displayParts.Add("Alt");
        if (modifiers.HasFlag(HotkeyModifiers.Shift)) displayParts.Add("Shift");
        if (modifiers.HasFlag(HotkeyModifiers.Windows)) displayParts.Add("Win");
        displayParts.Add(key.ToString());

        return new HotkeyGesture(virtualKey, modifiers, string.Join('+', displayParts));
    }

    internal bool IsPressed(uint virtualKey)
    {
        if (virtualKey != VirtualKey)
        {
            return false;
        }

        var actual = HotkeyModifiers.None;
        if (IsKeyDown(NativeMethods.VkControl)) actual |= HotkeyModifiers.Control;
        if (IsKeyDown(NativeMethods.VkMenu)) actual |= HotkeyModifiers.Alt;
        if (IsKeyDown(NativeMethods.VkShift)) actual |= HotkeyModifiers.Shift;
        if (IsKeyDown(NativeMethods.VkLWin) || IsKeyDown(NativeMethods.VkRWin)) actual |= HotkeyModifiers.Windows;
        return actual == Modifiers;
    }

    private static bool IsKeyDown(int key) => (NativeMethods.GetAsyncKeyState(key) & 0x8000) != 0;
}
