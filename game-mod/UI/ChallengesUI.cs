using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using CombustorChallenges.Rules;
using Il2CppGasSim;
using UnityEngine;

namespace CombustorChallenges
{
    /// <summary>IMGUI panel drawn from a GasSimHud.OnGUI postfix.</summary>
    public static class ChallengesUI
    {
        public static bool Visible;
        public static bool HideForCapture;
        public static bool PointerOver;
        public static bool ConfirmOpen;

        public static Rect PanelRect;
        public static Rect ChipRect;
        private static Vector2 _scroll;
        private static Vector2 _mouse;
        private static string _language;
        private static float _languageAt;
        private static GUIStyle _wrap;
        private static bool _errorLogged;

        private const float PanelWidth = 560f;
        private const float FooterHeight = 96f;

        public static void Draw(GasSimHud hud)
        {
            if (hud == null || HideForCapture)
            {
                PointerOver = false;
                return;
            }
            try
            {
                _mouse = Event.current != null ? Event.current.mousePosition : Vector2.zero;

                if (!Visible)
                {
                    DrawChip(hud);
                    PointerOver = ChipRect.Contains(_mouse);
                    return;
                }

                DrawPanel(hud);
                PointerOver = PanelRect.Contains(_mouse) || ChipRect.Contains(_mouse);
            }
            catch (Exception ex)
            {
                PointerOver = false;
                if (!_errorLogged)
                {
                    _errorLogged = true;
                    Log.Error("panel: " + ex);
                }
            }
        }

        public static bool CoversPoint(Vector2 point, bool screenSpace)
        {
            if (HideForCapture)
            {
                return false;
            }
            Vector2 flipped = new Vector2(point.x, Screen.height - point.y);
            if (Visible)
            {
                if (PanelRect.Contains(point) || (screenSpace && PanelRect.Contains(flipped)))
                {
                    return true;
                }
                return false;
            }
            if (ChipRect.Contains(point) || (screenSpace && ChipRect.Contains(flipped)))
            {
                return true;
            }
            return false;
        }

        public static void DrawPauseButton(GasSimHud hud)
        {
            if (hud == null || HideForCapture)
            {
                return;
            }
            try
            {
                GUIStyle button = hud._button ?? GUI.skin.button;
                string label = Tr("Challenges (F7)", "Retos (F7)");
                if (GUILayout.Button(label, button, GUILayout.Height(28f)))
                {
                    Visible = true;
                    hud.CloseMenu();
                }
            }
            catch (Exception ex)
            {
                Log.Verbose("pause button: " + ex.Message);
            }
        }

        private static void DrawChip(GasSimHud hud)
        {
            ChipRect = new Rect(Screen.width - 214f, Screen.height - 46f, 202f, 32f);
            GUILayout.BeginArea(ChipRect);
            GUIStyle button = hud._button ?? GUI.skin.button;
            EvaluationResult evaluation = ChallengesMod.Evaluation;
            string label = "CHALLENGES  [F7]";
            if (evaluation != null && evaluation.WarningCount > 0)
            {
                label += "  !" + evaluation.WarningCount;
            }
            Color previous = GUI.backgroundColor;
            if (evaluation != null && evaluation.WarningCount > 0)
            {
                GUI.backgroundColor = new Color(1f, 0.72f, 0.35f);
            }
            if (GUILayout.Button(label, button, GUILayout.Height(30f)))
            {
                Visible = true;
            }
            GUI.backgroundColor = previous;
            GUILayout.EndArea();
        }

        private static void DrawPanel(GasSimHud hud)
        {
            float width = Mathf.Min(PanelWidth, Screen.width - 24f);
            float height = Mathf.Min(Screen.height - 24f, 800f);
            PanelRect = new Rect(Screen.width - width - 12f, 12f, width, height);

            GUIStyle panel = hud._panel ?? GUI.skin.box;
            GUIStyle label = hud._label ?? GUI.skin.label;
            GUIStyle title = hud._title ?? label;
            GUIStyle dim = hud._dim ?? label;
            GUIStyle button = hud._button ?? GUI.skin.button;
            EnsureWrap(dim);

            GUI.Box(PanelRect, GUIContent.none, panel);
            GUILayout.BeginArea(new Rect(
                PanelRect.x + 12f,
                PanelRect.y + 10f,
                PanelRect.width - 24f,
                PanelRect.height - 18f));

            GUILayout.BeginHorizontal();
            GUILayout.Label("COMBUSTOR CHALLENGES", title);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("x", button, GUILayout.Width(26f), GUILayout.Height(22f)))
            {
                Visible = false;
                ConfirmOpen = false;
            }
            GUILayout.EndHorizontal();

            DrawStatusLine(dim);

            CampaignService campaign = ChallengesMod.Campaign;
            ChallengeDto active = campaign?.Active;
            if (active == null)
            {
                GUILayout.Space(10f);
                GUILayout.Label(Tr("No active challenge right now.", "Ahora mismo no hay reto activo."), label);
                double next = campaign?.SecondsUntilNext ?? -1;
                if (next >= 0)
                {
                    GUILayout.Label(
                        Tr("Next challenge in ", "Proximo reto en ") + Duration(next),
                        dim);
                }
                GUILayout.Space(8f);
                if (GUILayout.Button(Tr("Refresh", "Actualizar"), button, GUILayout.Height(26f)))
                {
                    ChallengesMod.RefreshNow();
                }
                GUILayout.EndArea();
                return;
            }

            if (ConfirmOpen)
            {
                DrawConfirm(label, dim, button);
                GUILayout.EndArea();
                return;
            }

            GUILayout.Label(active.Title, title);
            GUILayout.Label(
                Difficulty(active.Difficulty) + "   |   " +
                Tr("ends in ", "termina en ") + campaign.Countdown,
                dim);

            string participation = ParticipationText(campaign.Participation);
            if (!string.IsNullOrEmpty(participation))
            {
                GUILayout.Label(participation, dim);
            }

            float scrollHeight = Mathf.Max(
                120f,
                PanelRect.height - 18f - FooterHeight - GUILayoutUtility.GetLastRect().y);

            _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.Height(scrollHeight));

            if (!string.IsNullOrEmpty(active.Description))
            {
                GUILayout.Label(Wrap(active.Description, 82), _wrap);
                GUILayout.Space(4f);
            }
            if (!string.IsNullOrEmpty(active.Instructions))
            {
                GUILayout.Label(Tr("INSTRUCTIONS", "INSTRUCCIONES"), dim);
                GUILayout.Label(Wrap(active.Instructions, 82), _wrap);
                GUILayout.Space(6f);
            }

            DrawRules(active, dim, label);
            DrawObjectives(active, dim, label);
            DrawLiveCheck(dim, label);
            DrawMetrics(dim);

            GUILayout.Space(6f);
            GUILayout.EndScrollView();

            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tr("Refresh", "Actualizar"), button, GUILayout.Height(24f)))
            {
                ChallengesMod.RefreshNow();
            }
            if (GUILayout.Button(Tr("Catalog", "Catalogo"), button, GUILayout.Height(24f)))
            {
                ChallengesMod.UploadCatalog();
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(2f);
            bool canFinish = campaign != null
                && campaign.HasChallenge
                && campaign.RemainingSeconds > 0
                && campaign.Participation != "approved"
                && campaign.SubmitStatus != SubmitState.Uploading;
            bool previousEnabled = GUI.enabled;
            GUI.enabled = canFinish;
            Color previousColor = GUI.backgroundColor;
            GUI.backgroundColor = canFinish ? new Color(1f, 0.55f, 0.25f) : previousColor;
            if (GUILayout.Button("FINISH  /  " + Tr("SUBMIT", "ENVIAR"), button, GUILayout.Height(34f)))
            {
                ConfirmOpen = true;
                _scroll = Vector2.zero;
            }
            GUI.backgroundColor = previousColor;
            GUI.enabled = previousEnabled;

            DrawFooter(dim, campaign);
            GUILayout.EndArea();
        }

        private static void DrawStatusLine(GUIStyle dim)
        {
            CampaignService campaign = ChallengesMod.Campaign;
            if (campaign == null)
            {
                return;
            }
            Color previous = GUI.color;
            if (!string.IsNullOrEmpty(campaign.Error))
            {
                GUI.color = new Color(1f, 0.55f, 0.5f);
                GUILayout.Label(
                    Tr("OFFLINE", "SIN CONEXION") + "  -  " + campaign.Error,
                    dim);
            }
            else
            {
                GUI.color = new Color(0.55f, 0.9f, 0.6f);
                GUILayout.Label(
                    Tr("ONLINE", "EN LINEA") + "  -  " + campaign.PlayerName,
                    dim);
            }
            GUI.color = previous;
        }

        private static void DrawConfirm(GUIStyle label, GUIStyle dim, GUIStyle button)
        {
            GUILayout.Space(18f);
            GUILayout.Label(Tr("Submit this engine?", "Enviar este motor?"), label);
            GUILayout.Space(6f);
            GUILayout.Label(
                Wrap(
                    Tr(
                        "The game takes a screenshot and uploads the engine snapshot, the metrics and the rule report. " +
                        "Warnings do not reject the entry: an administrator reviews it.",
                        "El juego toma una captura y sube la instantanea del motor, las metricas y el informe de reglas. " +
                        "Los avisos no rechazan la entrada: un administrador la revisa."),
                    80),
                _wrap);
            GUILayout.Space(10f);
            GUILayout.Label(
                Tr("Challenge: ", "Reto: ") + (ChallengesMod.Campaign?.Active?.Title ?? ""),
                dim);
            GUILayout.Space(12f);
            GUILayout.BeginHorizontal();
            Color previous = GUI.backgroundColor;
            GUI.backgroundColor = new Color(1f, 0.55f, 0.25f);
            if (GUILayout.Button("YES, SUBMIT", button, GUILayout.Height(32f)))
            {
                ConfirmOpen = false;
                ChallengesMod.BeginSubmit();
            }
            GUI.backgroundColor = previous;
            if (GUILayout.Button(Tr("Cancel", "Cancelar"), button, GUILayout.Height(32f)))
            {
                ConfirmOpen = false;
            }
            GUILayout.EndHorizontal();
        }

        private static void DrawRules(ChallengeDto active, GUIStyle dim, GUIStyle label)
        {
            RulesDto rules = active.Rules;
            if (rules == null)
            {
                return;
            }
            GUILayout.Label(Tr("RULES", "REGLAS"), dim);

            Line(Tr("Allowed components", "Componentes permitidos"), rules.AllowedTools, dim);
            Line(Tr("Forbidden components", "Componentes prohibidos"), rules.ForbiddenTools, dim);
            Line(Tr("Allowed materials", "Materiales permitidos"), rules.AllowedMaterials, dim);
            Line(Tr("Forbidden materials", "Materiales prohibidos"), rules.ForbiddenMaterials, dim);
            Line(Tr("Allowed gases", "Gases permitidos"), rules.AllowedGases, dim);
            Line(Tr("Forbidden gases", "Gases prohibidos"), rules.ForbiddenGases, dim);

            if (rules.Required != null && rules.Required.Count > 0)
            {
                foreach (var required in rules.Required)
                {
                    string text = Tr("Required", "Obligatorio") + ": " + required.MinCount + " x " + required.Kind;
                    if (required.MaxCount.HasValue)
                    {
                        text += " (max " + required.MaxCount.Value + ")";
                    }
                    GUILayout.Label(Wrap(text, 82), _wrap);
                }
            }

            LimitsDto limits = rules.Limits;
            if (limits != null)
            {
                var parts = new List<string>();
                if (limits.MaxInjectors.HasValue) parts.Add("max injectors " + limits.MaxInjectors.Value);
                if (limits.MaxInjectorRate.HasValue) parts.Add("max injector rate " + Num(limits.MaxInjectorRate.Value));
                if (limits.MaxTotalInjectorRate.HasValue) parts.Add("max total rate " + Num(limits.MaxTotalInjectorRate.Value));
                if (limits.MaxWallCells.HasValue) parts.Add("max wall cells " + limits.MaxWallCells.Value);
                if (limits.MinThrust.HasValue) parts.Add("min thrust " + Num(limits.MinThrust.Value));
                if (limits.MaxThrust.HasValue) parts.Add("max thrust " + Num(limits.MaxThrust.Value));
                if (limits.MinEfficiency.HasValue) parts.Add("min efficiency " + Num(limits.MinEfficiency.Value));
                if (parts.Count > 0)
                {
                    GUILayout.Label(Wrap(Tr("Limits", "Limites") + ": " + string.Join(", ", parts), 82), _wrap);
                }
            }
            GUILayout.Space(6f);
        }

        private static void DrawObjectives(ChallengeDto active, GUIStyle dim, GUIStyle label)
        {
            if (active.Objectives == null || active.Objectives.Count == 0)
            {
                return;
            }
            GUILayout.Label(Tr("OBJECTIVES", "OBJETIVOS"), dim);
            EvaluationResult evaluation = ChallengesMod.Evaluation;
            foreach (var objective in active.Objectives)
            {
                ObjectiveResult result = evaluation?.Objectives.FirstOrDefault(
                    item => string.Equals(item.Id, objective.Id, StringComparison.OrdinalIgnoreCase));
                string mark = result != null && result.Completed ? "[x] " : "[ ] ";
                GUILayout.Label(Wrap(mark + objective.Title, 80), _wrap);
                if (result != null && !string.IsNullOrEmpty(result.Detail))
                {
                    GUILayout.Label("    " + result.Detail, dim);
                }
            }
            GUILayout.Space(6f);
        }

        private static void DrawLiveCheck(GUIStyle dim, GUIStyle label)
        {
            EvaluationResult evaluation = ChallengesMod.Evaluation;
            if (evaluation == null)
            {
                return;
            }
            GUILayout.Label(Tr("LIVE CHECK", "COMPROBACION"), dim);
            if (evaluation.Violations.Count == 0)
            {
                Color previous = GUI.color;
                GUI.color = new Color(0.55f, 0.9f, 0.6f);
                GUILayout.Label(Tr("All checked rules pass.", "Todas las reglas comprobadas se cumplen."), label);
                GUI.color = previous;
            }
            else
            {
                Color previous = GUI.color;
                GUI.color = new Color(1f, 0.72f, 0.35f);
                GUILayout.Label(
                    evaluation.Violations.Count + " " + Tr("warning(s)", "aviso(s)"),
                    label);
                int shown = 0;
                foreach (Violation violation in evaluation.Violations)
                {
                    if (shown >= 8)
                    {
                        GUILayout.Label(
                            "+" + (evaluation.Violations.Count - shown) + Tr(" more", " mas"),
                            dim);
                        break;
                    }
                    GUILayout.Label(Wrap("- " + violation.Message, 82), _wrap);
                    shown++;
                }
                GUI.color = previous;
            }
            GUILayout.Space(6f);
        }

        private static void DrawMetrics(GUIStyle dim)
        {
            EngineSnapshot snapshot = ChallengesMod.Snapshot;
            if (snapshot == null)
            {
                return;
            }
            GUILayout.Label(Tr("ENGINE METRICS", "METRICAS DEL MOTOR"), dim);
            Metric(snapshot, "Thrust", "Thrust", dim);
            Metric(snapshot, "ChamberPressure", "Chamber pressure", dim);
            Metric(snapshot, "ChamberTemperature", "Chamber temperature", dim);
            Metric(snapshot, "MassFlow", "Mass flow", dim);
            Metric(snapshot, "Efficiency", "Efficiency", dim);
            GUILayout.Label(
                Tr("Components", "Componentes") + ": " + snapshot.Components.Count +
                "   " + Tr("walls", "paredes") + ": " + snapshot.TotalWallCells,
                dim);
        }

        private static void Metric(EngineSnapshot snapshot, string key, string label, GUIStyle dim)
        {
            double value = snapshot.Metric(key);
            if (double.IsNaN(value))
            {
                return;
            }
            GUILayout.Label(label + ": " + Num(value), dim);
        }

        private static void DrawFooter(GUIStyle dim, CampaignService campaign)
        {
            if (campaign == null)
            {
                return;
            }
            string status = campaign.SubmitMessage;
            if (!string.IsNullOrEmpty(status))
            {
                Color previous = GUI.color;
                GUI.color = campaign.SubmitStatus == SubmitState.Failed
                    ? new Color(1f, 0.55f, 0.5f)
                    : new Color(0.6f, 0.9f, 0.65f);
                GUILayout.Label(Wrap(status, 80), _wrap);
                GUI.color = previous;
            }
            if (Time.realtimeSinceStartup < ChallengesMod.StatusUntil && !string.IsNullOrEmpty(ChallengesMod.StatusMessage))
            {
                GUILayout.Label(Wrap(ChallengesMod.StatusMessage, 80), _wrap);
            }
            if (!string.IsNullOrEmpty(campaign.CatalogMessage))
            {
                GUILayout.Label(campaign.CatalogMessage, dim);
            }
        }

        private static void Line(string label, List<string> values, GUIStyle dim)
        {
            if (values == null || values.Count == 0)
            {
                return;
            }
            GUILayout.Label(Wrap(label + ": " + string.Join(", ", values), 82), _wrap);
        }

        private static string ParticipationText(string value)
        {
            switch ((value ?? "none").ToLowerInvariant())
            {
                case "open": return Tr("Attempt open.", "Intento abierto.");
                case "submitted": return Tr("Submitted - waiting for review.", "Enviado - pendiente de revision.");
                case "approved": return Tr("Approved - participation closed.", "Aprobado - participacion cerrada.");
                case "rejected": return Tr("Rejected - you can try again.", "Rechazado - puedes volver a intentarlo.");
                case "expired": return Tr("Previous attempt expired.", "El intento anterior expiro.");
                default: return "";
            }
        }

        private static string Difficulty(string value)
        {
            string text = (value ?? "normal").ToUpperInvariant();
            return text;
        }

        private static string Duration(double seconds)
        {
            if (seconds < 0)
            {
                return "-";
            }
            var span = TimeSpan.FromSeconds(seconds);
            if (span.TotalDays >= 1)
            {
                return ((int)span.TotalDays) + "d " + span.Hours + "h";
            }
            return string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}:{2:00}",
                (int)span.TotalHours, span.Minutes, span.Seconds);
        }

        private static string Num(double value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static void EnsureWrap(GUIStyle basis)
        {
            if (_wrap == null)
            {
                _wrap = new GUIStyle(basis)
                {
                    wordWrap = true,
                    richText = true,
                    fontSize = Math.Max(11, basis.fontSize),
                };
            }
        }

        private static string Wrap(string text, int width)
        {
            if (string.IsNullOrEmpty(text))
            {
                return "";
            }
            var output = new StringBuilder(text.Length + 16);
            foreach (string rawLine in text.Replace("\r", "").Split('\n'))
            {
                string line = rawLine.TrimEnd();
                if (line.Length <= width)
                {
                    output.AppendLine(line);
                    continue;
                }
                int column = 0;
                foreach (string word in line.Split(' '))
                {
                    if (column > 0 && column + word.Length + 1 > width)
                    {
                        output.AppendLine();
                        column = 0;
                    }
                    if (column > 0)
                    {
                        output.Append(' ');
                        column++;
                    }
                    output.Append(word);
                    column += word.Length;
                }
                output.AppendLine();
            }
            return output.ToString();
        }

        private static string Tr(string english, string spanish)
        {
            try
            {
                float now = Time.realtimeSinceStartup;
                if (_language == null || now >= _languageAt)
                {
                    _languageAt = now + 1f;
                    _language = L.Language ?? "en";
                }
                return _language != null && _language.StartsWith("es", StringComparison.OrdinalIgnoreCase)
                    ? spanish
                    : english;
            }
            catch
            {
                return english;
            }
        }
    }
}
