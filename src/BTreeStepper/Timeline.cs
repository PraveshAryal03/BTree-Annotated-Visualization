using System.Collections.Immutable;
using System.Text.RegularExpressions;

namespace BTreeStepper
{
  /// <summary>
  /// Every operation the learner ran, and which step is on screen.
  /// Going back never changes the tree. A new operation always starts from the
  /// tree produced by the latest operation and is added at the end.
  /// </summary>
  public sealed record Timeline(Rules Rules)
  {
    public ImmutableArray<Operation> Operations { get; init; } = ImmutableArray<Operation>.Empty;
    public int OpIndex { get; init; } = -1;
    public int StepIndex { get; init; }

    public StepNode? LatestTree => Operations.IsEmpty ? null : Operations[^1].After;
    public Operation? CurrentOperation => OpIndex >= 0 ? Operations[OpIndex] : null;
    public Step? CurrentStep => CurrentOperation?.Steps[StepIndex];

    public bool CanGoBack => OpIndex > 0 || (OpIndex == 0 && StepIndex > 0);

    public bool CanGoForward => CurrentOperation is Operation op
      && (StepIndex < op.Steps.Length - 1 || OpIndex < Operations.Length - 1);

    public Timeline Add(Operation operation) => this with
    {
      Operations = Operations.Add(operation),
      OpIndex = Operations.Length,
      StepIndex = 0,
    };

    public Timeline Forward()
    {
      if (!CanGoForward) return this;
      return StepIndex < CurrentOperation!.Steps.Length - 1
        ? this with { StepIndex = StepIndex + 1 }
        : this with { OpIndex = OpIndex + 1, StepIndex = 0 };
    }

    public Timeline Back()
    {
      if (!CanGoBack) return this;
      return StepIndex > 0
        ? this with { StepIndex = StepIndex - 1 }
        : this with { OpIndex = OpIndex - 1, StepIndex = Operations[OpIndex - 1].Steps.Length - 1 };
    }

    public Timeline GoTo(int opIndex, int stepIndex)
    {
      if (opIndex < 0 || opIndex >= Operations.Length)
        throw new ArgumentOutOfRangeException(nameof(opIndex));
      if (stepIndex < 0 || stepIndex >= Operations[opIndex].Steps.Length)
        throw new ArgumentOutOfRangeException(nameof(stepIndex));
      return this with { OpIndex = opIndex, StepIndex = stepIndex };
    }

    public Timeline ToOperationStart() => Operations.IsEmpty ? this : this with { StepIndex = 0 };

    public Timeline ToOperationEnd() => CurrentOperation is Operation op
      ? this with { StepIndex = op.Steps.Length - 1 }
      : this;
  }

  /// <summary>Turns what the learner typed into keys, or explains what is wrong.</summary>
  public static class KeyParser
  {
    public const int MinKey = 0;
    public const int MaxKey = 999;
    public const int MaxKeysPerEntry = 30;

    /// <summary>Parse "10, 20 30" into [10, 20, 30].</summary>
    /// <exception cref="FormatException">With a message that can be shown to the learner.</exception>
    public static List<int> Parse(string text)
    {
      string[] tokens = Regex.Split(text.Trim(), @"[\s,;]+").Where(t => t.Length > 0).ToArray();
      if (tokens.Length == 0)
        throw new FormatException("Type a number first, for example 50.");
      if (tokens.Length > MaxKeysPerEntry)
        throw new FormatException($"Please enter at most {MaxKeysPerEntry} numbers at once.");
      var keys = new List<int>();
      foreach (string token in tokens)
      {
        if (!Regex.IsMatch(token, @"^-?\d{1,9}$"))
          throw new FormatException($"'{token}' is not a whole number.");
        int value = int.Parse(token);
        if (value < MinKey || value > MaxKey)
          throw new FormatException($"{value} is out of range; use numbers {MinKey}–{MaxKey}.");
        keys.Add(value);
      }
      return keys;
    }

    /// <summary>Parse the two ends of a range, e.g. "20" and "50".</summary>
    /// <exception cref="FormatException">With a message that can be shown to the learner.</exception>
    public static (int Low, int High) ParseRange(string fromText, string toText)
    {
      if (string.IsNullOrWhiteSpace(fromText) || string.IsNullOrWhiteSpace(toText))
        throw new FormatException("Type both ends of the range, for example 20 to 50.");
      List<int> from = Parse(fromText), to = Parse(toText);
      if (from.Count != 1 || to.Count != 1)
        throw new FormatException("Each end of the range must be a single number.");
      if (from[0] > to[0])
        throw new FormatException($"The range must go from small to big: {from[0]} is bigger than {to[0]}.");
      return (from[0], to[0]);
    }
  }
}
