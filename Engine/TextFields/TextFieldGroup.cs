namespace Engine;

/// <summary>
/// The fields of one form, in order: Tab and Shift+Tab move the keyboard between them, round and round, and
/// Enter in a field whose <see cref="TextFieldOptions.Enter"/> key is <see cref="EnterKey.Next"/> moves it on
/// to the next. Disabled fields are passed over.
/// </summary>
public sealed class TextFieldGroup
{
    private readonly TextField[] _fields;

    public TextFieldGroup(params TextField[] fields)
    {
        _fields = fields;
    }

    public IReadOnlyList<TextField> Fields => _fields;

    /// <summary>
    /// After every field's Update: moves the keyboard as the keys pressed in them ask. True when Enter was pressed
    /// in a field that doesn't hand on to the next, such as the last: the form is sent.
    /// </summary>
    public bool Update()
    {
        for (int i = 0; i < _fields.Length; i++)
        {
            var events = _fields[i].Events;
            if (events.Tab != 0)
            {
                Neighbour(i, events.Tab, wrap: true)?.Focus();
                return false;
            }
            if (!events.Submitted) continue;
            if (_fields[i].Options.Enter == EnterKey.Next && Neighbour(i, 1, wrap: false) is TextField next)
            {
                next.Focus();
                return false;
            }
            return true;
        }
        return false;
    }

    /// <summary>The nearest enabled field from <paramref name="from"/> in <paramref name="step"/>'s direction, if any.</summary>
    private TextField? Neighbour(int from, int step, bool wrap)
    {
        int n = _fields.Length;
        for (int k = 1; k < n; k++)
        {
            int i = from + step * k;
            if (!wrap && (i < 0 || i >= n)) return null;
            var field = _fields[((i % n) + n) % n];
            if (field.Enabled) return field;
        }
        return null;
    }
}
