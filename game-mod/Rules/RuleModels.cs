using System;
using System.Collections.Generic;

namespace CombustorChallenges.Rules
{
    /// <summary>Pure data model of an engine, independent from the game types.</summary>
    public sealed class EngineSnapshot
    {
        public int Width;
        public int Height;
        public string GridLabel = "";
        public readonly List<ComponentSnapshot> Components = new List<ComponentSnapshot>();
        public readonly Dictionary<string, int> Counts =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, int> WallCells =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, double> Metrics =
            new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, object> Settings = new Dictionary<string, object>();

        public int TotalWallCells;
        public int InjectorCount;
        public double MaxInjectorRate;
        public double TotalInjectorRate;

        public int Count(string kind)
        {
            return Counts.TryGetValue(kind, out int value) ? value : 0;
        }

        public double Metric(string name)
        {
            return Metrics.TryGetValue(name, out double value) ? value : double.NaN;
        }
    }

    public sealed class ComponentSnapshot
    {
        public string Kind = "";
        public string Material;
        public string Gas;
        public int? X;
        public int? Y;
        public readonly Dictionary<string, object> Properties =
            new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
    }

    public sealed class RequiredComponentRule
    {
        public string Kind = "";
        public int MinCount = 1;
        public int? MaxCount;
    }

    public sealed class NumericLimits
    {
        public int? MaxInjectors;
        public double? MaxInjectorRate;
        public double? MaxTotalInjectorRate;
        public int? MaxWallCells;
        public double? MinThrust;
        public double? MaxThrust;
        public double? MinEfficiency;
    }

    public sealed class RuleSet
    {
        public readonly List<string> AllowedTools = new List<string>();
        public readonly List<string> ForbiddenTools = new List<string>();
        public readonly List<string> AllowedMaterials = new List<string>();
        public readonly List<string> ForbiddenMaterials = new List<string>();
        public readonly List<string> AllowedGases = new List<string>();
        public readonly List<string> ForbiddenGases = new List<string>();
        public readonly List<RequiredComponentRule> Required = new List<RequiredComponentRule>();
        public NumericLimits Limits = new NumericLimits();
    }

    public sealed class ObjectiveSpecModel
    {
        public string Id = "";
        public string Title = "";
        public string Description = "";
        public string Metric;
        public double? Target;
    }

    public sealed class ObjectiveResult
    {
        public string Id = "";
        public string Title = "";
        public bool Completed;
        public string Detail = "";
    }

    public sealed class Violation
    {
        public string RuleId = "";
        public string Severity = "warning";
        public string Message = "";
        public ComponentSnapshot Component;
    }

    public sealed class EvaluationResult
    {
        public readonly List<Violation> Violations = new List<Violation>();
        public readonly List<string> PassedRules = new List<string>();
        public readonly List<ObjectiveResult> Objectives = new List<ObjectiveResult>();
        public string Summary = "";

        public int WarningCount => Violations.Count;
    }
}
