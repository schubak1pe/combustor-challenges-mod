using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace CombustorChallenges.Rules
{
    /// <summary>
    /// WARNING-ONLY rule evaluation.  It never mutates the engine and never
    /// blocks anything; it only describes what does not match the challenge.
    /// </summary>
    public static class RuleEngine
    {
        public static EvaluationResult Evaluate(
            EngineSnapshot snapshot,
            RuleSet rules,
            IReadOnlyList<ObjectiveSpecModel> objectives)
        {
            var result = new EvaluationResult();
            if (snapshot == null)
            {
                result.Summary = "No engine snapshot.";
                return result;
            }
            rules ??= new RuleSet();
            objectives ??= Array.Empty<ObjectiveSpecModel>();

            var allowedTools = Set(rules.AllowedTools);
            var forbiddenTools = Set(rules.ForbiddenTools);
            var allowedMaterials = Set(rules.AllowedMaterials);
            var forbiddenMaterials = Set(rules.ForbiddenMaterials);
            var allowedGases = Set(rules.AllowedGases);
            var forbiddenGases = Set(rules.ForbiddenGases);

            var violated = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // ---- tools ---------------------------------------------------- //
            bool toolsConfigured = allowedTools.Count > 0 || forbiddenTools.Count > 0;
            foreach (var pair in snapshot.Counts.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
            {
                string kind = pair.Key;
                int count = pair.Value;
                if (count <= 0)
                {
                    continue;
                }
                if (forbiddenTools.Contains(kind))
                {
                    violated.Add("tools");
                    result.Violations.Add(new Violation
                    {
                        RuleId = "tool.forbidden",
                        Message = $"Forbidden component: {kind} x{count}",
                        Component = snapshot.Components.FirstOrDefault(c => Eq(c.Kind, kind)),
                    });
                }
                else if (allowedTools.Count > 0 && !allowedTools.Contains(kind))
                {
                    violated.Add("tools");
                    result.Violations.Add(new Violation
                    {
                        RuleId = "tool.not_allowed",
                        Message = $"Component not in the allowed list: {kind} x{count}",
                        Component = snapshot.Components.FirstOrDefault(c => Eq(c.Kind, kind)),
                    });
                }
            }

            // "Wall" is a tool value even though walls are stored per cell.
            if (snapshot.TotalWallCells > 0)
            {
                if (forbiddenTools.Contains("Wall"))
                {
                    violated.Add("tools");
                    result.Violations.Add(new Violation
                    {
                        RuleId = "tool.forbidden",
                        Message = $"Forbidden component: Wall ({snapshot.TotalWallCells} cells)",
                    });
                }
                else if (allowedTools.Count > 0 && !allowedTools.Contains("Wall"))
                {
                    violated.Add("tools");
                    result.Violations.Add(new Violation
                    {
                        RuleId = "tool.not_allowed",
                        Message = $"Walls are not in the allowed list ({snapshot.TotalWallCells} cells)",
                    });
                }
            }

            // ---- materials ------------------------------------------------- //
            bool materialsConfigured = allowedMaterials.Count > 0 || forbiddenMaterials.Count > 0;
            foreach (var material in DistinctMaterials(snapshot))
            {
                if (forbiddenMaterials.Contains(material))
                {
                    violated.Add("materials");
                    result.Violations.Add(new Violation
                    {
                        RuleId = "material.forbidden",
                        Message = $"Forbidden material: {material}",
                        Component = snapshot.Components.FirstOrDefault(c => Eq(c.Material, material)),
                    });
                }
                else if (allowedMaterials.Count > 0 && !allowedMaterials.Contains(material))
                {
                    violated.Add("materials");
                    result.Violations.Add(new Violation
                    {
                        RuleId = "material.not_allowed",
                        Message = $"Material not in the allowed list: {material}",
                        Component = snapshot.Components.FirstOrDefault(c => Eq(c.Material, material)),
                    });
                }
            }

            // ---- gases ----------------------------------------------------- //
            bool gasesConfigured = allowedGases.Count > 0 || forbiddenGases.Count > 0;
            foreach (string gas in DistinctGases(snapshot))
            {
                if (forbiddenGases.Contains(gas))
                {
                    violated.Add("gases");
                    result.Violations.Add(new Violation
                    {
                        RuleId = "gas.forbidden",
                        Message = $"Forbidden gas: {gas}",
                        Component = snapshot.Components.FirstOrDefault(c => Eq(c.Gas, gas)),
                    });
                }
                else if (allowedGases.Count > 0 && !allowedGases.Contains(gas))
                {
                    violated.Add("gases");
                    result.Violations.Add(new Violation
                    {
                        RuleId = "gas.not_allowed",
                        Message = $"Gas not in the allowed list: {gas}",
                        Component = snapshot.Components.FirstOrDefault(c => Eq(c.Gas, gas)),
                    });
                }
            }

            // ---- required quantities -------------------------------------- //
            bool requiredConfigured = rules.Required != null && rules.Required.Count > 0;
            if (requiredConfigured)
            {
                foreach (var required in rules.Required)
                {
                    int count = snapshot.Count(required.Kind);
                    if (count < required.MinCount)
                    {
                        violated.Add("required");
                        result.Violations.Add(new Violation
                        {
                            RuleId = "component.required",
                            Message = $"Requires at least {required.MinCount} x {required.Kind} (found {count})",
                        });
                    }
                    if (required.MaxCount.HasValue && count > required.MaxCount.Value)
                    {
                        violated.Add("required");
                        result.Violations.Add(new Violation
                        {
                            RuleId = "component.max",
                            Message = $"Allows at most {required.MaxCount.Value} x {required.Kind} (found {count})",
                        });
                    }
                }
            }

            // ---- numeric limits ------------------------------------------- //
            var limits = rules.Limits ?? new NumericLimits();
            bool limitsConfigured = LimitsConfigured(limits);
            if (limitsConfigured)
            {
                if (limits.MaxInjectors.HasValue && snapshot.InjectorCount > limits.MaxInjectors.Value)
                {
                    violated.Add("limits");
                    result.Violations.Add(new Violation
                    {
                        RuleId = "limit.max_injectors",
                        Message = $"Maximum {limits.MaxInjectors.Value} injectors (found {snapshot.InjectorCount})",
                    });
                }
                if (limits.MaxInjectorRate.HasValue && snapshot.MaxInjectorRate > limits.MaxInjectorRate.Value + 1e-6)
                {
                    violated.Add("limits");
                    result.Violations.Add(new Violation
                    {
                        RuleId = "limit.max_injector_rate",
                        Message = $"An injector exceeds {Num(limits.MaxInjectorRate.Value)} mol/s (highest {Num(snapshot.MaxInjectorRate)})",
                    });
                }
                if (limits.MaxTotalInjectorRate.HasValue && snapshot.TotalInjectorRate > limits.MaxTotalInjectorRate.Value + 1e-6)
                {
                    violated.Add("limits");
                    result.Violations.Add(new Violation
                    {
                        RuleId = "limit.max_total_injector_rate",
                        Message = $"Total injector flow exceeds {Num(limits.MaxTotalInjectorRate.Value)} mol/s (found {Num(snapshot.TotalInjectorRate)})",
                    });
                }
                if (limits.MaxWallCells.HasValue && snapshot.TotalWallCells > limits.MaxWallCells.Value)
                {
                    violated.Add("limits");
                    result.Violations.Add(new Violation
                    {
                        RuleId = "limit.max_wall_cells",
                        Message = $"Maximum {limits.MaxWallCells.Value} wall cells (found {snapshot.TotalWallCells})",
                    });
                }
                CheckMetric(snapshot, "Thrust", limits.MinThrust, limits.MaxThrust,
                    "limit.thrust", "Thrust", violated, result);
                CheckMetric(snapshot, "Efficiency", limits.MinEfficiency, null,
                    "limit.efficiency", "Efficiency", violated, result);
            }

            // ---- objectives ----------------------------------------------- //
            foreach (var objective in objectives)
            {
                var evaluation = new ObjectiveResult
                {
                    Id = objective.Id,
                    Title = objective.Title,
                };
                if (string.IsNullOrEmpty(objective.Metric) || !objective.Target.HasValue)
                {
                    evaluation.Completed = false;
                    evaluation.Detail = "Manual objective";
                }
                else
                {
                    double value = snapshot.Metric(objective.Metric);
                    if (double.IsNaN(value))
                    {
                        evaluation.Completed = false;
                        evaluation.Detail = "Metric unavailable: " + objective.Metric;
                    }
                    else
                    {
                        evaluation.Completed = value + 1e-6 >= objective.Target.Value;
                        evaluation.Detail = $"{Num(value)} / {Num(objective.Target.Value)}";
                    }
                }
                result.Objectives.Add(evaluation);
            }

            if (toolsConfigured && !violated.Contains("tools"))
            {
                result.PassedRules.Add("tools");
            }
            if (materialsConfigured && !violated.Contains("materials"))
            {
                result.PassedRules.Add("materials");
            }
            if (gasesConfigured && !violated.Contains("gases"))
            {
                result.PassedRules.Add("gases");
            }
            if (requiredConfigured && !violated.Contains("required"))
            {
                result.PassedRules.Add("required");
            }
            if (limitsConfigured && !violated.Contains("limits"))
            {
                result.PassedRules.Add("limits");
            }
            int complete = result.Objectives.Count(o => o.Completed);
            if (result.Objectives.Count > 0 && complete == result.Objectives.Count)
            {
                result.PassedRules.Add("objectives");
            }

            result.Summary = string.Format(
                CultureInfo.InvariantCulture,
                "{0} warning(s), {1}/{2} objectives",
                result.Violations.Count,
                complete,
                result.Objectives.Count);
            return result;
        }

        private static void CheckMetric(
            EngineSnapshot snapshot,
            string metric,
            double? min,
            double? max,
            string ruleId,
            string label,
            HashSet<string> violated,
            EvaluationResult result)
        {
            if (!min.HasValue && !max.HasValue)
            {
                return;
            }
            double value = snapshot.Metric(metric);
            if (double.IsNaN(value))
            {
                return;
            }
            if (min.HasValue && value + 1e-6 < min.Value)
            {
                violated.Add("limits");
                result.Violations.Add(new Violation
                {
                    RuleId = ruleId + ".min",
                    Message = $"{label} below {Num(min.Value)} (found {Num(value)})",
                });
            }
            if (max.HasValue && value - 1e-6 > max.Value)
            {
                violated.Add("limits");
                result.Violations.Add(new Violation
                {
                    RuleId = ruleId + ".max",
                    Message = $"{label} above {Num(max.Value)} (found {Num(value)})",
                });
            }
        }

        private static bool LimitsConfigured(NumericLimits limits)
        {
            return limits.MaxInjectors.HasValue
                || limits.MaxInjectorRate.HasValue
                || limits.MaxTotalInjectorRate.HasValue
                || limits.MaxWallCells.HasValue
                || limits.MinThrust.HasValue
                || limits.MaxThrust.HasValue
                || limits.MinEfficiency.HasValue;
        }

        private static IEnumerable<string> DistinctMaterials(EngineSnapshot snapshot)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string material in snapshot.WallCells.Keys)
            {
                if (!string.IsNullOrEmpty(material) && seen.Add(material))
                {
                    yield return material;
                }
            }
            foreach (var component in snapshot.Components)
            {
                if (!string.IsNullOrEmpty(component.Material) && seen.Add(component.Material))
                {
                    yield return component.Material;
                }
            }
        }

        private static IEnumerable<string> DistinctGases(EngineSnapshot snapshot)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var component in snapshot.Components)
            {
                if (!string.IsNullOrEmpty(component.Gas) && seen.Add(component.Gas))
                {
                    yield return component.Gas;
                }
            }
        }

        private static HashSet<string> Set(IEnumerable<string> values)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (values != null)
            {
                foreach (string value in values)
                {
                    if (!string.IsNullOrEmpty(value))
                    {
                        set.Add(value);
                    }
                }
            }
            return set;
        }

        private static bool Eq(string a, string b)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        private static string Num(double value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }
    }
}
