using System.Text;
using System.Windows.Automation;
using TheEye.Core;

namespace TheEye.Services;

public sealed class AccessibilityTextService
{
    private static readonly HashSet<ControlType> NameBearingControlTypes =
    [
        ControlType.Text,
        ControlType.Edit,
        ControlType.Button,
        ControlType.CheckBox,
        ControlType.RadioButton,
        ControlType.Hyperlink,
        ControlType.ListItem,
        ControlType.DataItem,
        ControlType.MenuItem,
        ControlType.TabItem,
        ControlType.HeaderItem,
        ControlType.TreeItem
    ];

    public async Task<string> ExtractTextAsync(IntPtr windowHandle, CancellationToken cancellationToken)
    {
        var completion = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                completion.TrySetResult(Extract(windowHandle, cancellationToken));
            }
            catch (OperationCanceledException)
            {
                completion.TrySetCanceled(cancellationToken);
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
            }
        })
        {
            IsBackground = true,
            Name = "TheEye UI Automation text extraction"
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        try
        {
            return await completion.Task.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
        }
        catch (TimeoutException)
        {
            return "";
        }
    }

    private static string Extract(IntPtr windowHandle, CancellationToken cancellationToken)
    {
        AutomationElement root;
        try
        {
            root = AutomationElement.FromHandle(windowHandle);
        }
        catch (ElementNotAvailableException)
        {
            return "";
        }

        var lines = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        AddIfUseful(TryGetText(root), lines, seen);

        AutomationElementCollection descendants;
        try
        {
            descendants = root.FindAll(TreeScope.Descendants, Condition.TrueCondition);
        }
        catch (Exception exception) when (exception is ElementNotAvailableException or InvalidOperationException)
        {
            return string.Join(Environment.NewLine, lines);
        }

        var limit = Math.Min(descendants.Count, 2_000);
        var currentLength = lines.Sum(line => line.Length + Environment.NewLine.Length);
        for (var index = 0; index < limit && currentLength < AppConstants.MaximumExtractedTextLength; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string? text;
            try
            {
                text = TryGetText(descendants[index]);
            }
            catch (Exception exception) when (exception is ElementNotAvailableException or InvalidOperationException)
            {
                continue;
            }

            if (AddIfUseful(text, lines, seen)) currentLength += text!.Length + Environment.NewLine.Length;
        }

        var result = string.Join(Environment.NewLine, lines);
        return result.Length <= AppConstants.MaximumExtractedTextLength
            ? result
            : result[..AppConstants.MaximumExtractedTextLength];
    }

    private static string? TryGetText(AutomationElement element)
    {
        if (element.TryGetCurrentPattern(TextPattern.Pattern, out var textPatternObject) &&
            textPatternObject is TextPattern textPattern)
        {
            var text = textPattern.DocumentRange.GetText(-1);
            if (!string.IsNullOrWhiteSpace(text)) return text;
        }

        if (element.TryGetCurrentPattern(ValuePattern.Pattern, out var valuePatternObject) &&
            valuePatternObject is ValuePattern valuePattern &&
            !string.IsNullOrWhiteSpace(valuePattern.Current.Value))
        {
            return valuePattern.Current.Value;
        }

        var controlType = element.Current.ControlType;
        return NameBearingControlTypes.Contains(controlType) ? element.Current.Name : null;
    }

    private static bool AddIfUseful(string? value, ICollection<string> lines, ISet<string> seen)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var normalized = NormalizeWhitespace(value);
        if (normalized.Length < 2 || !seen.Add(normalized)) return false;
        lines.Add(normalized);
        return true;
    }

    private static string NormalizeWhitespace(string value)
    {
        var builder = new StringBuilder(value.Length);
        var lastWasWhitespace = false;
        foreach (var character in value.Trim())
        {
            if (char.IsWhiteSpace(character))
            {
                if (!lastWasWhitespace) builder.Append(' ');
                lastWasWhitespace = true;
            }
            else
            {
                builder.Append(character);
                lastWasWhitespace = false;
            }
        }

        return builder.ToString();
    }
}
