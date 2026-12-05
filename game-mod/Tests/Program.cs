using System;
using System.Collections.Generic;
using System.Linq;
using CombustorChallenges.Rules;

namespace RuleTests
{
    /// <summary>
    /// Offline tests for the pure rule engine.  These run without the game and
    /// without MelonLoader, so the warning logic can be verified in CI.
    /// </summary>
    internal static class Program
    {
        private static int _failures;

        private static int Main()
        {
            ForbiddenToolWarns();
            AllowedWhitelistWarns();
            MaterialsAndGases();
            RequiredComponents();
            NumericLimits();
            Objectives();
            WarningOnlyDoesNotMutate();
            WallRules();

            Console.WriteLine(_failures == 0
                ? "ALL RULE TESTS PASSED"
                : _failures + " RULE TEST(S) FAILED");
            return _failures == 0 ? 0 : 1;
        }

        private static void ForbiddenToolWarns()
        {
            var snapshot = Snapshot();
            Component(snapshot, "BlackHole");
            var rules = new RuleSet();
            rules.ForbiddenTools.Add("BlackHole");
            var result = RuleEngine.Evaluate(snapshot, rules, null);
            Check("forbidden tool warns", result.Violations.Any(v => v.RuleId == "tool.forbidden"));
            Check("forbidden tool message", result.Violations[0].Message.Contains("BlackHole"));
            Check("tools not passed", !result.PassedRules.Contains("tools"));
        }

        private static void AllowedWhitelistWarns()
        {
            var snapshot = Snapshot();
            Component(snapshot, "Piston");
            var rules = new RuleSet();
            rules.AllowedTools.Add("Generator");
            var result = RuleEngine.Evaluate(snapshot, rules, null);
            Check("whitelist warns", result.Violations.Any(v => v.RuleId == "tool.not_allowed"));
        }

        private static void MaterialsAndGases()
        {
            var snapshot = Snapshot();
            Component(snapshot, "Valve", material: "Uranium", gas: null);
            var rules = new RuleSet();
            rules.ForbiddenMaterials.Add("Uranium");
            rules.AllowedGases.Add("Fuel");
            var result = RuleEngine.Evaluate(snapshot, rules, null);
            Check("forbidden material", result.Violations.Any(v => v.RuleId == "material.forbidden"));
        }

        private static void RequiredComponents()
        {
            var snapshot = Snapshot();
            Component(snapshot, "Valve");
            var rules = new RuleSet();
            rules.Required.Add(new RequiredComponentRule { Kind = "Valve", MinCount = 2 });
            var result = RuleEngine.Evaluate(snapshot, rules, null);
            Check("required count", result.Violations.Any(v => v.RuleId == "component.required"));

            var rules2 = new RuleSet();
            rules2.Required.Add(new RequiredComponentRule { Kind = "Valve", MinCount = 1, MaxCount = 1 });
            var result2 = RuleEngine.Evaluate(snapshot, rules2, null);
            Check("required satisfied", result2.Violations.Count == 0);
        }

        private static void NumericLimits()
        {
            var snapshot = Snapshot();
            var generator = Component(snapshot, "Generator");
            generator.Properties["rate"] = 250.0;
            snapshot.InjectorCount = 2;
            snapshot.MaxInjectorRate = 250;
            snapshot.TotalInjectorRate = 300;
            var rules = new RuleSet();
            rules.Limits.MaxInjectors = 1;
            rules.Limits.MaxInjectorRate = 100;
            rules.Limits.MaxTotalInjectorRate = 200;
            var result = RuleEngine.Evaluate(snapshot, rules, null);
            Check("max injectors", result.Violations.Any(v => v.RuleId == "limit.max_injectors"));
            Check("max rate", result.Violations.Any(v => v.RuleId == "limit.max_injector_rate"));
            Check("max total rate", result.Violations.Any(v => v.RuleId == "limit.max_total_injector_rate"));
        }

        private static void Objectives()
        {
            var snapshot = Snapshot();
            snapshot.Metrics["Thrust"] = 150;
            var objectives = new List<ObjectiveSpecModel>
            {
                new ObjectiveSpecModel { Id = "o1", Title = "Thrust", Metric = "Thrust", Target = 100 },
                new ObjectiveSpecModel { Id = "o2", Title = "More", Metric = "Thrust", Target = 500 },
            };
            var result = RuleEngine.Evaluate(snapshot, new RuleSet(), objectives);
            Check("objective met", result.Objectives[0].Completed);
            Check("objective missed", !result.Objectives[1].Completed);
        }

        private static void WarningOnlyDoesNotMutate()
        {
            var snapshot = Snapshot();
            Component(snapshot, "BlackHole");
            int before = snapshot.Components.Count;
            var rules = new RuleSet();
            rules.ForbiddenTools.Add("BlackHole");
            RuleEngine.Evaluate(snapshot, rules, null);
            Check("snapshot unchanged", snapshot.Components.Count == before);
        }

        private static void WallRules()
        {
            var snapshot = Snapshot();
            snapshot.WallCells["Uranium"] = 10;
            snapshot.TotalWallCells = 10;
            snapshot.Counts["Wall"] = 10;
            var rules = new RuleSet();
            rules.ForbiddenTools.Add("Wall");
            rules.ForbiddenMaterials.Add("Uranium");
            var result = RuleEngine.Evaluate(snapshot, rules, null);
            Check("wall tool", result.Violations.Any(v => v.RuleId == "tool.forbidden" && v.Message.Contains("Wall")));
            Check("wall material", result.Violations.Any(v => v.RuleId == "material.forbidden"));
        }

        private static EngineSnapshot Snapshot()
        {
            return new EngineSnapshot { Width = 256, Height = 160, GridLabel = "256x160" };
        }

        private static ComponentSnapshot Component(
            EngineSnapshot snapshot,
            string kind,
            string material = null,
            string gas = null)
        {
            var component = new ComponentSnapshot
            {
                Kind = kind,
                Material = material,
                Gas = gas,
                X = 10,
                Y = 20,
            };
            snapshot.Components.Add(component);
            snapshot.Counts.TryGetValue(kind, out int count);
            snapshot.Counts[kind] = count + 1;
            if (kind == "Generator")
            {
                snapshot.InjectorCount++;
            }
            return component;
        }

        private static void Check(string name, bool condition)
        {
            if (condition)
            {
                Console.WriteLine("PASS  " + name);
            }
            else
            {
                _failures++;
                Console.WriteLine("FAIL  " + name);
            }
        }
    }
}
