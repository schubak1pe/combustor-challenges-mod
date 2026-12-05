using System;
using System.Collections.Generic;
using System.Globalization;
using CombustorChallenges.Rules;
using Il2CppGasSim;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace CombustorChallenges
{
    /// <summary>Reads the live game grid into the pure rule-engine snapshot.</summary>
    public static class SnapshotBuilder
    {
        public static EngineSnapshot Build(GasSimulation sim)
        {
            var snapshot = new EngineSnapshot();
            if (sim == null)
            {
                return snapshot;
            }
            GasGrid grid = null;
            try
            {
                grid = sim.Grid;
            }
            catch (Exception ex)
            {
                Log.Verbose("Grid unavailable: " + ex.Message);
            }
            if (grid == null)
            {
                return snapshot;
            }

            try
            {
                snapshot.Width = grid.Width;
                snapshot.Height = grid.Height;
                snapshot.GridLabel = grid.Width + "x" + grid.Height;
                snapshot.Settings["isSandbox"] = SafeBool(() => sim.IsSandbox);
            }
            catch (Exception ex)
            {
                Log.Verbose("grid header: " + ex.Message);
            }

            CountWalls(grid, snapshot);
            CountGenerators(grid, snapshot);
            CountValves(grid, snapshot);
            CountPistons(grid, snapshot);
            CountFilters(grid, snapshot);
            CountTurbines(grid, snapshot);
            CountOneWays(grid, snapshot);
            CountIgniters(grid, snapshot);
            CountBlackHoles(grid, snapshot);
            ReadSettings(sim, snapshot);
            ReadMetrics(sim, snapshot);

            if (snapshot.TotalWallCells > 0)
            {
                snapshot.Counts["Wall"] = snapshot.TotalWallCells;
            }
            return snapshot;
        }

        private static void CountWalls(GasGrid grid, EngineSnapshot snapshot)
        {
            try
            {
                Il2CppStructArray<byte> solid = grid.Solid;
                if (solid == null)
                {
                    return;
                }
                int cells = Math.Min(grid.CellCount, solid.Length);
                for (int index = 0; index < cells; index++)
                {
                    byte value = solid[index];
                    if (value == 0)
                    {
                        continue;
                    }
                    int material = value - 1;
                    string name = MaterialName(grid, material);
                    snapshot.WallCells.TryGetValue(name, out int count);
                    snapshot.WallCells[name] = count + 1;
                    snapshot.TotalWallCells++;
                }
                foreach (var pair in snapshot.WallCells)
                {
                    var component = new ComponentSnapshot
                    {
                        Kind = "Wall",
                        Material = pair.Key,
                    };
                    component.Properties["cells"] = pair.Value;
                    snapshot.Components.Add(component);
                }
            }
            catch (Exception ex)
            {
                Log.Verbose("walls: " + ex.Message);
            }
        }

        private static void CountGenerators(GasGrid grid, EngineSnapshot snapshot)
        {
            try
            {
                var list = grid.Generators;
                if (list == null)
                {
                    return;
                }
                for (int i = 0; i < list.Count; i++)
                {
                    Generator item = list[i];
                    if (item == null)
                    {
                        continue;
                    }
                    var component = new ComponentSnapshot
                    {
                        Kind = "Generator",
                        Gas = SpeciesName(grid, item.species),
                        X = item.x,
                        Y = item.y,
                    };
                    component.Properties["rate"] = (double)item.rate;
                    component.Properties["radius"] = (double)item.radius;
                    component.Properties["temperature"] = (double)item.temperature;
                    component.Properties["maxPressure"] = (double)item.maxPressure;
                    component.Properties["enabled"] = item.enabled;
                    Add(snapshot, component);
                    snapshot.InjectorCount++;
                    snapshot.TotalInjectorRate += item.rate;
                    if (item.rate > snapshot.MaxInjectorRate)
                    {
                        snapshot.MaxInjectorRate = item.rate;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Verbose("generators: " + ex.Message);
            }
        }

        private static void CountValves(GasGrid grid, EngineSnapshot snapshot)
        {
            try
            {
                var list = grid.Valves;
                if (list == null)
                {
                    return;
                }
                for (int i = 0; i < list.Count; i++)
                {
                    Valve item = list[i];
                    if (item == null)
                    {
                        continue;
                    }
                    var component = new ComponentSnapshot
                    {
                        Kind = "Valve",
                        Material = MaterialName(grid, item.material),
                        X = item.x,
                        Y = item.y,
                    };
                    component.Properties["length"] = item.length;
                    component.Properties["vertical"] = item.vertical;
                    component.Properties["open"] = item.open;
                    component.Properties["mode"] = item.mode.ToString();
                    component.Properties["sensor"] = item.sensor.ToString();
                    component.Properties["threshold"] = (double)item.threshold;
                    component.Properties["band"] = (double)item.band;
                    Add(snapshot, component);
                }
            }
            catch (Exception ex)
            {
                Log.Verbose("valves: " + ex.Message);
            }
        }

        private static void CountPistons(GasGrid grid, EngineSnapshot snapshot)
        {
            try
            {
                var list = grid.Pistons;
                if (list == null)
                {
                    return;
                }
                for (int i = 0; i < list.Count; i++)
                {
                    Piston item = list[i];
                    if (item == null)
                    {
                        continue;
                    }
                    var component = new ComponentSnapshot
                    {
                        Kind = "Piston",
                        Material = MaterialName(grid, item.material),
                        X = item.x,
                        Y = item.y,
                    };
                    component.Properties["length"] = item.length;
                    component.Properties["width"] = item.width;
                    component.Properties["horizontal"] = item.horizontal;
                    component.Properties["massPerCell"] = (double)item.massPerCell;
                    component.Properties["damping"] = (double)item.damping;
                    component.Properties["travelBack"] = (double)item.travelBack;
                    component.Properties["travelForward"] = (double)item.travelForward;
                    Add(snapshot, component);
                }
            }
            catch (Exception ex)
            {
                Log.Verbose("pistons: " + ex.Message);
            }
        }

        private static void CountFilters(GasGrid grid, EngineSnapshot snapshot)
        {
            try
            {
                var list = grid.Filters;
                if (list == null)
                {
                    return;
                }
                for (int i = 0; i < list.Count; i++)
                {
                    Filter item = list[i];
                    if (item == null)
                    {
                        continue;
                    }
                    var component = new ComponentSnapshot
                    {
                        Kind = "Filter",
                        Material = MaterialName(grid, item.material),
                        X = item.x,
                        Y = item.y,
                    };
                    component.Properties["length"] = item.length;
                    component.Properties["vertical"] = item.vertical;
                    component.Properties["minSize"] = (double)item.minSize;
                    component.Properties["maxSize"] = (double)item.maxSize;
                    component.Properties["permeability"] = (double)item.permeability;
                    Add(snapshot, component);
                }
            }
            catch (Exception ex)
            {
                Log.Verbose("filters: " + ex.Message);
            }
        }

        private static void CountTurbines(GasGrid grid, EngineSnapshot snapshot)
        {
            try
            {
                var list = grid.Turbines;
                if (list == null)
                {
                    return;
                }
                for (int i = 0; i < list.Count; i++)
                {
                    Turbine item = list[i];
                    if (item == null)
                    {
                        continue;
                    }
                    var component = new ComponentSnapshot
                    {
                        Kind = "Turbine",
                        X = item.x,
                        Y = item.y,
                    };
                    component.Properties["length"] = item.length;
                    component.Properties["vertical"] = item.vertical;
                    component.Properties["forward"] = item.forward;
                    component.Properties["on"] = item.on;
                    component.Properties["power"] = (double)item.power;
                    component.Properties["maxSpeed"] = (double)item.maxSpeed;
                    Add(snapshot, component);
                }
            }
            catch (Exception ex)
            {
                Log.Verbose("turbines: " + ex.Message);
            }
        }

        private static void CountOneWays(GasGrid grid, EngineSnapshot snapshot)
        {
            try
            {
                var list = grid.OneWays;
                if (list == null)
                {
                    return;
                }
                for (int i = 0; i < list.Count; i++)
                {
                    OneWayGate item = list[i];
                    if (item == null)
                    {
                        continue;
                    }
                    var component = new ComponentSnapshot
                    {
                        Kind = "OneWay",
                        Material = MaterialName(grid, item.material),
                        X = item.x,
                        Y = item.y,
                    };
                    component.Properties["length"] = item.length;
                    component.Properties["vertical"] = item.vertical;
                    component.Properties["forward"] = item.forward;
                    component.Properties["limit"] = (double)item.limit;
                    Add(snapshot, component);
                }
            }
            catch (Exception ex)
            {
                Log.Verbose("oneways: " + ex.Message);
            }
        }

        private static void CountIgniters(GasGrid grid, EngineSnapshot snapshot)
        {
            try
            {
                var list = grid.Igniters;
                if (list == null)
                {
                    return;
                }
                for (int i = 0; i < list.Count; i++)
                {
                    Igniter item = list[i];
                    if (item == null)
                    {
                        continue;
                    }
                    var component = new ComponentSnapshot
                    {
                        Kind = "Igniter",
                        X = item.x,
                        Y = item.y,
                    };
                    component.Properties["radius"] = (double)item.radius;
                    component.Properties["temperature"] = (double)item.temperature;
                    component.Properties["enabled"] = item.enabled;
                    Add(snapshot, component);
                }
            }
            catch (Exception ex)
            {
                Log.Verbose("igniters: " + ex.Message);
            }
        }

        private static void CountBlackHoles(GasGrid grid, EngineSnapshot snapshot)
        {
            try
            {
                var list = grid.BlackHoles;
                if (list == null)
                {
                    return;
                }
                for (int i = 0; i < list.Count; i++)
                {
                    BlackHole item = list[i];
                    if (item == null)
                    {
                        continue;
                    }
                    var component = new ComponentSnapshot
                    {
                        Kind = "BlackHole",
                        X = item.x,
                        Y = item.y,
                    };
                    component.Properties["radius"] = (double)item.radius;
                    component.Properties["rate"] = (double)item.rate;
                    component.Properties["enabled"] = item.enabled;
                    Add(snapshot, component);
                }
            }
            catch (Exception ex)
            {
                Log.Verbose("blackholes: " + ex.Message);
            }
        }

        private static void ReadSettings(GasSimulation sim, EngineSnapshot snapshot)
        {
            try
            {
                SimSettings settings = sim.settings;
                if (settings == null)
                {
                    return;
                }
                snapshot.Settings["timeScale"] = (double)settings.timeScale;
                snapshot.Settings["ambientTemperature"] = (double)settings.ambientTemperature;
                snapshot.Settings["ambientAmount"] = (double)settings.ambientAmount;
                snapshot.Settings["gravity"] = (double)settings.gravity;
                snapshot.Settings["vacuumAmbient"] = settings.vacuumAmbient;
            }
            catch (Exception ex)
            {
                Log.Verbose("settings: " + ex.Message);
            }
        }

        private static void ReadMetrics(GasSimulation sim, EngineSnapshot snapshot)
        {
            try
            {
                EngineProbe probe = sim.engine;
                if (probe == null)
                {
                    return;
                }
                AddMetric(snapshot, "Thrust", probe.Thrust);
                AddMetric(snapshot, "ChamberPressure", probe.ChamberPressure);
                AddMetric(snapshot, "ChamberTemperature", probe.ChamberTemperature);
                AddMetric(snapshot, "MassFlow", probe.MassFlow);
                AddMetric(snapshot, "ExitPressure", probe.ExitPressure);
                AddMetric(snapshot, "ExitMach", probe.ExitMach);
                AddMetric(snapshot, "ExhaustVelocity", probe.ExhaustVelocity);
                AddMetric(snapshot, "CharacteristicVelocity", probe.CharacteristicVelocity);
                AddMetric(snapshot, "ThrustCoefficient", probe.ThrustCoefficient);
                AddMetric(snapshot, "SpecificImpulse", probe.SpecificImpulse);
                AddMetric(snapshot, "Efficiency", probe.Efficiency);
                AddMetric(snapshot, "Roughness", probe.Roughness);
                AddMetric(snapshot, "ChugFrequency", probe.ChugFrequency);
                AddMetric(snapshot, "ChemicalPower", probe.ChemicalPower);
                AddMetric(snapshot, "AbsorbedPower", probe.AbsorbedPower);
                AddMetric(snapshot, "JetPower", probe.JetPower);
                AddMetric(snapshot, "ExhaustPower", probe.ExhaustPower);
                AddMetric(snapshot, "PowerRatio", probe.PowerRatio);
                AddMetric(snapshot, "ThroatArea", probe.ThroatArea);
                AddMetric(snapshot, "ExitArea", probe.ExitArea);
                AddMetric(snapshot, "ExpansionRatio", probe.ExpansionRatio);
                AddMetric(snapshot, "ChamberPressureRaw", probe.ChamberPressureRaw);
                snapshot.Metrics["HasGeometry"] = probe.HasGeometry ? 1 : 0;
            }
            catch (Exception ex)
            {
                Log.Verbose("metrics: " + ex.Message);
            }
        }

        private static void AddMetric(EngineSnapshot snapshot, string name, float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return;
            }
            snapshot.Metrics[name] = value;
        }

        private static void Add(EngineSnapshot snapshot, ComponentSnapshot component)
        {
            snapshot.Components.Add(component);
            snapshot.Counts.TryGetValue(component.Kind, out int count);
            snapshot.Counts[component.Kind] = count + 1;
        }

        private static string SpeciesName(GasGrid grid, int index)
        {
            try
            {
                Il2CppReferenceArray<SpeciesDef> species = grid.Species;
                if (species == null || index < 0 || index >= species.Length)
                {
                    return "?";
                }
                SpeciesDef definition = species[index];
                string name = definition.name;
                return string.IsNullOrEmpty(name) ? "?" : name;
            }
            catch
            {
                return "?";
            }
        }

        private static string MaterialName(GasGrid grid, int index)
        {
            try
            {
                Il2CppReferenceArray<WallDef> walls = grid.Walls;
                if (walls == null || index < 0 || index >= walls.Length)
                {
                    return "?";
                }
                WallDef definition = walls[index];
                string name = definition.name;
                return string.IsNullOrEmpty(name) ? "?" : name;
            }
            catch
            {
                return "?";
            }
        }

        private static bool SafeBool(Func<bool> getter)
        {
            try
            {
                return getter();
            }
            catch
            {
                return false;
            }
        }

        public static string Num(double value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }
    }
}
