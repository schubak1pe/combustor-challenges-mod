using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using System.Security.Cryptography;
using Il2CppGasSim;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader.Utils;
using UnityEngine;

namespace CombustorChallenges
{
    public static class GameInfo
    {
        private static string _hash = "";
        private static int _started;
        private static string _hashError = "";

        public static string GameVersion
        {
            get
            {
                try
                {
                    return Application.version ?? "";
                }
                catch
                {
                    return "";
                }
            }
        }

        public static string UnityVersion
        {
            get
            {
                try
                {
                    return Application.unityVersion ?? "";
                }
                catch
                {
                    return "";
                }
            }
        }

        public static string GameHash => _hash;
        public static string HashError => _hashError;

        public static void WarmUp()
        {
            if (Interlocked.Exchange(ref _started, 1) != 0)
            {
                return;
            }
            Task.Run(() =>
            {
                try
                {
                    string path = Path.Combine(MelonEnvironment.GameRootDirectory, "GameAssembly.dll");
                    if (!File.Exists(path))
                    {
                        _hashError = "GameAssembly.dll not found";
                        return;
                    }
                    using var stream = File.OpenRead(path);
                    using var sha = SHA256.Create();
                    byte[] digest = sha.ComputeHash(stream);
                    var text = new System.Text.StringBuilder(digest.Length * 2);
                    foreach (byte value in digest)
                    {
                        text.Append(value.ToString("x2", CultureInfo.InvariantCulture));
                    }
                    _hash = text.ToString();
                }
                catch (Exception ex)
                {
                    _hashError = ex.Message;
                    Log.Warn("could not hash GameAssembly.dll: " + ex.Message);
                }
            });
        }
    }

    /// <summary>Exports the real game catalog in the backend's stable-id format.</summary>
    public static class CatalogBuilder
    {
        private static readonly string[] FallbackTools =
        {
            "Wall", "Generator", "Gas", "Heat", "Vacuum", "Igniter",
            "Valve", "Piston", "Filter", "Turbine", "BlackHole", "OneWay",
        };

        private static readonly string[] FallbackMaterials =
        {
            "Bedrock", "Steel", "Ceramic", "Copper", "Composite", "Carbon",
            "Titanium", "Uranium", "Tungsten", "Aluminum", "Lead", "Inconel", "Diamond",
        };

        private static readonly string[] FallbackGases =
        {
            "Air", "Fuel", "Oxidizer", "Exhaust", "Coolant", "Pyronite", "Aetherite",
            "Voidsalt", "Nyxflux", "Riftfire", "Thorite", "Ashglass", "Solarine",
            "Umbrite", "Eventide", "Cinder", "Lumen", "Blastite", "Volatine", "Steam",
            "Rimefire", "Abhorrite", "Dormite", "Brimstone", "Blight", "Hollowite",
            "Knockite", "Hammerine", "Crushite",
        };

        public static Dictionary<string, object> Build()
        {
            var catalog = new Dictionary<string, object>
            {
                ["game_version"] = GameInfo.GameVersion,
                ["game_hash"] = GameInfo.GameHash,
                ["unity_version"] = GameInfo.UnityVersion,
                ["exported_at"] = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                ["tools"] = BuildTools(),
                ["materials"] = BuildMaterials(),
                ["gases"] = BuildGases(),
                ["reactions"] = BuildReactions(),
                ["components"] = BuildComponents(),
                ["metrics"] = BuildMetrics(),
            };
            return catalog;
        }

        private static List<Dictionary<string, object>> BuildTools()
        {
            var list = new List<Dictionary<string, object>>();
            string[] names = FallbackTools;
            try
            {
                names = Enum.GetNames(typeof(Tool));
            }
            catch (Exception ex)
            {
                Log.Warn("Tool enum unavailable; using known list: " + ex.Message);
            }
            for (int index = 0; index < names.Length; index++)
            {
                string name = names[index];
                list.Add(new Dictionary<string, object>
                {
                    ["id"] = "tool." + Slug(name),
                    ["name"] = name,
                    ["category"] = "tools",
                    ["type"] = "tool",
                    ["index"] = index,
                    ["properties"] = new Dictionary<string, string>(),
                });
            }
            return list;
        }

        private static List<Dictionary<string, object>> BuildMaterials()
        {
            var list = new List<Dictionary<string, object>>();
            try
            {
                Il2CppReferenceArray<WallDef> walls = SimDefaults.Walls();
                if (walls == null)
                {
                    return list;
                }
                for (int index = 0; index < walls.Length; index++)
                {
                    WallDef wall = walls[index];
                    string name = Safe(wall.name, "material-" + index);
                    list.Add(new Dictionary<string, object>
                    {
                        ["id"] = "material." + Slug(name),
                        ["name"] = name,
                        ["category"] = "walls",
                        ["type"] = "material",
                        ["index"] = index,
                        ["properties"] = new Dictionary<string, string>
                        {
                            ["displayName"] = Safe(wall.DisplayName, name),
                            ["color"] = ColorHex(wall.color),
                            ["capacityScale"] = wall.capacityScale.ToString(CultureInfo.InvariantCulture),
                            ["conductionScale"] = wall.conductionScale.ToString(CultureInfo.InvariantCulture),
                            ["maxTemperature"] = wall.maxTemperature.ToString(CultureInfo.InvariantCulture),
                            ["maxPressure"] = wall.maxPressure.ToString(CultureInfo.InvariantCulture),
                            ["maxImpact"] = wall.maxImpact.ToString(CultureInfo.InvariantCulture),
                        },
                    });
                }
            }
            catch (Exception ex)
            {
                Log.Warn("could not export materials: " + ex.Message);
            }
            if (list.Count == 0)
            {
                for (int index = 0; index < FallbackMaterials.Length; index++)
                {
                    string name = FallbackMaterials[index];
                    list.Add(new Dictionary<string, object>
                    {
                        ["id"] = "material." + Slug(name),
                        ["name"] = name,
                        ["category"] = "walls",
                        ["type"] = "material",
                        ["index"] = index,
                        ["properties"] = new Dictionary<string, string>(),
                    });
                }
            }
            return list;
        }

        private static List<Dictionary<string, object>> BuildGases()
        {
            var list = new List<Dictionary<string, object>>();
            try
            {
                Il2CppReferenceArray<SpeciesDef> species = SimDefaults.Species();
                if (species == null)
                {
                    return list;
                }
                for (int index = 0; index < species.Length; index++)
                {
                    SpeciesDef gas = species[index];
                    string name = Safe(gas.name, "gas-" + index);
                    list.Add(new Dictionary<string, object>
                    {
                        ["id"] = "gas." + Slug(name),
                        ["name"] = name,
                        ["category"] = "gases",
                        ["type"] = "species",
                        ["index"] = index,
                        ["properties"] = new Dictionary<string, string>
                        {
                            ["displayName"] = Safe(gas.DisplayName, name),
                            ["color"] = ColorHex(gas.color),
                            ["molarMass"] = gas.molarMass.ToString(CultureInfo.InvariantCulture),
                            ["heatCapacity"] = gas.heatCapacity.ToString(CultureInfo.InvariantCulture),
                            ["diffusivity"] = gas.diffusivity.ToString(CultureInfo.InvariantCulture),
                        },
                    });
                }
            }
            catch (Exception ex)
            {
                Log.Warn("could not export gases: " + ex.Message);
            }
            if (list.Count == 0)
            {
                for (int index = 0; index < FallbackGases.Length; index++)
                {
                    string name = FallbackGases[index];
                    list.Add(new Dictionary<string, object>
                    {
                        ["id"] = "gas." + Slug(name),
                        ["name"] = name,
                        ["category"] = "gases",
                        ["type"] = "species",
                        ["index"] = index,
                        ["properties"] = new Dictionary<string, string>(),
                    });
                }
            }
            return list;
        }

        private static List<Dictionary<string, object>> BuildReactions()
        {
            var list = new List<Dictionary<string, object>>();
            try
            {
                Il2CppReferenceArray<ReactionDef> reactions = SimDefaults.Reactions();
                if (reactions == null)
                {
                    return list;
                }
                for (int index = 0; index < reactions.Length; index++)
                {
                    ReactionDef reaction = reactions[index];
                    string name = Safe(reaction.name, "reaction-" + index);
                    list.Add(new Dictionary<string, object>
                    {
                        ["id"] = "reaction." + Slug(name),
                        ["name"] = name,
                        ["category"] = "reactions",
                        ["type"] = "reaction",
                        ["index"] = index,
                        ["properties"] = new Dictionary<string, string>
                        {
                            ["displayName"] = Safe(reaction.DisplayName, name),
                            ["enabled"] = reaction.enabled ? "true" : "false",
                            ["ignitionTemperature"] = reaction.ignitionTemperature.ToString(CultureInfo.InvariantCulture),
                            ["maxTemperature"] = reaction.maxTemperature.ToString(CultureInfo.InvariantCulture),
                            ["minPressure"] = reaction.minPressure.ToString(CultureInfo.InvariantCulture),
                            ["maxPressure"] = reaction.maxPressure.ToString(CultureInfo.InvariantCulture),
                            ["rate"] = reaction.rate.ToString(CultureInfo.InvariantCulture),
                            ["energyRelease"] = reaction.energyRelease.ToString(CultureInfo.InvariantCulture),
                        },
                    });
                }
            }
            catch (Exception ex)
            {
                Log.Warn("could not export reactions: " + ex.Message);
            }
            return list;
        }

        private static List<Dictionary<string, object>> BuildComponents()
        {
            var list = new List<Dictionary<string, object>>();
            AddComponent(list, "Generator", new Dictionary<string, string>
            {
                ["rate"] = "float", ["radius"] = "float", ["species"] = "gas-index",
                ["temperature"] = "float", ["maxPressure"] = "float", ["enabled"] = "bool",
            });
            AddComponent(list, "Valve", new Dictionary<string, string>
            {
                ["length"] = "int", ["vertical"] = "bool", ["material"] = "material-index",
                ["open"] = "bool", ["mode"] = "ValveMode", ["sensor"] = "ValveSensor",
                ["threshold"] = "float", ["band"] = "float", ["minHoldSeconds"] = "float",
            });
            AddComponent(list, "Piston", new Dictionary<string, string>
            {
                ["length"] = "int", ["width"] = "int", ["horizontal"] = "bool",
                ["material"] = "material-index", ["massPerCell"] = "float", ["damping"] = "float",
                ["travelBack"] = "float", ["travelForward"] = "float",
            });
            AddComponent(list, "Filter", new Dictionary<string, string>
            {
                ["length"] = "int", ["vertical"] = "bool", ["material"] = "material-index",
                ["minSize"] = "float", ["maxSize"] = "float", ["permeability"] = "float",
            });
            AddComponent(list, "Turbine", new Dictionary<string, string>
            {
                ["length"] = "int", ["vertical"] = "bool", ["forward"] = "bool",
                ["on"] = "bool", ["power"] = "float", ["maxSpeed"] = "float",
            });
            AddComponent(list, "OneWay", new Dictionary<string, string>
            {
                ["length"] = "int", ["vertical"] = "bool", ["forward"] = "bool",
                ["material"] = "material-index", ["limit"] = "float",
            });
            AddComponent(list, "Igniter", new Dictionary<string, string>
            {
                ["radius"] = "float", ["temperature"] = "float", ["enabled"] = "bool",
            });
            AddComponent(list, "BlackHole", new Dictionary<string, string>
            {
                ["radius"] = "float", ["rate"] = "float", ["enabled"] = "bool",
            });
            AddComponent(list, "Wall", new Dictionary<string, string>
            {
                ["material"] = "material-index", ["cells"] = "int",
            });
            return list;
        }

        private static void AddComponent(
            List<Dictionary<string, object>> list,
            string kind,
            Dictionary<string, string> properties)
        {
            list.Add(new Dictionary<string, object>
            {
                ["id"] = "component." + Slug(kind),
                ["name"] = kind,
                ["category"] = "components",
                ["type"] = "part",
                ["properties"] = properties,
            });
        }

        private static List<Dictionary<string, object>> BuildMetrics()
        {
            string[] names =
            {
                "Thrust", "ChamberPressure", "ChamberTemperature", "MassFlow", "ExitPressure",
                "ExitMach", "ExhaustVelocity", "CharacteristicVelocity", "ThrustCoefficient",
                "SpecificImpulse", "Efficiency", "Roughness", "ChugFrequency", "ChemicalPower",
                "AbsorbedPower", "JetPower", "ExhaustPower", "PowerRatio", "ThroatArea",
                "ExitArea", "ExpansionRatio",
            };
            var list = new List<Dictionary<string, object>>();
            foreach (string name in names)
            {
                list.Add(new Dictionary<string, object>
                {
                    ["id"] = "metric." + Slug(name),
                    ["name"] = name,
                    ["category"] = "metrics",
                    ["type"] = "metric",
                    ["properties"] = new Dictionary<string, string> { ["source"] = "EngineProbe" },
                });
            }
            return list;
        }

        private static string Safe(string value, string fallback)
        {
            return string.IsNullOrEmpty(value) ? fallback : value;
        }

        private static string ColorHex(Color color)
        {
            try
            {
                return "#" + ColorUtility.ToHtmlStringRGB(color);
            }
            catch
            {
                return "#FFFFFF";
            }
        }

        public static string Slug(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return "unknown";
            }
            var builder = new System.Text.StringBuilder(name.Length);
            foreach (char c in name.Trim().ToLowerInvariant())
            {
                if (char.IsLetterOrDigit(c))
                {
                    builder.Append(c);
                }
                else if (builder.Length > 0 && builder[builder.Length - 1] != '.')
                {
                    builder.Append('.');
                }
            }
            return builder.ToString().Trim('.');
        }
    }
}
