using MelonLoader;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

[assembly: MelonInfo(typeof(FacialExpressionsMod.FacialExpressionMod), "Facial Expressions Mod", "0.1.0", "Foxydenon88")]
[assembly: MelonGame("Alta", "A Township Tale")]

namespace FacialExpressionsMod
{
public sealed class FacialExpressionMod : MelonMod
{
    public const string PluginGuid = "com.keyon.att.facialexpressions";
    public const string PluginName = "Facial Expressions Mod";
    public const string PluginVersion = "0.1.0";

    private readonly List<FaceTarget> targets = new List<FaceTarget>();
    private readonly string[] includeTerms =
    {
        "eye", "eyelid", "lid", "brow", "mouth", "jaw", "lip", "cheek", "face", "nose"
    };
    private readonly string[] excludeTerms =
    {
        "collider", "collision", "hitbox", "trigger", "volume", "sensor", "bounds"
    };

    private const KeyCode ToggleKey = KeyCode.F8;
    private Rect windowRect = new Rect(620f, 60f, 680f, 700f);
    private Vector2 scroll;
    private Vector2 expressionScroll;
    private bool showWindow = true;
    private bool applyToNearestAvatar = true;
    private bool autoBlink = true;
    private bool blinkHeld;
    private float nextBlinkAt;
    private float blinkUntil;
    private float nextAutoScanAt = 2f;
    private int autoScanAttempts;
    private string search = "";
    private string expressionName = "expression";
    private string expressionStatus = "";
    private string expressionsDirectory;
    private readonly List<string> expressionFiles = new List<string>();
    private Transform selectedRoot;
    private SkinnedMeshRenderer selectedSkinnedMesh;

    public override void OnInitializeMelon()
    {
        MelonLogger.Msg(string.Format("{0} loaded. Press {1} to open the face editor.", PluginName, ToggleKey));
        expressionsDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "UserData", "FacialExpressionsMod", "Expressions");
        Directory.CreateDirectory(expressionsDirectory);
        RefreshExpressionFiles();
        ScheduleNextBlink();
        ScanFaceTargets();
    }

    public override void OnUpdate()
    {
        UpdateBlink();
        TryAutoScanAfterLoad();
    }

    public override void OnLateUpdate()
    {
        ApplyTargets();
    }

    public override void OnGUI()
    {
        HandleGuiKeys();

        if (!showWindow)
        {
            if (GUI.Button(new Rect(Screen.width - 84f, 36f, 72f, 28f), "Face"))
            {
                showWindow = true;
                ScanFaceTargets();
            }

            return;
        }

        windowRect = GUI.Window(771230, windowRect, DrawWindow, "Facial Expressions");
    }

    private void HandleGuiKeys()
    {
        Event current = Event.current;
        if (current == null || current.type != EventType.KeyDown)
        {
            return;
        }

        if (current.keyCode == ToggleKey)
        {
            showWindow = !showWindow;
            if (showWindow)
            {
                ScanFaceTargets();
            }

            current.Use();
        }
        else if (showWindow && current.keyCode == KeyCode.F5)
        {
            ScanFaceTargets();
            current.Use();
        }
    }

    private void DrawWindow(int id)
    {
        GUILayout.BeginVertical();
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Close", GUILayout.Width(60f)))
        {
            showWindow = false;
        }

        if (GUILayout.Button("Scan", GUILayout.Width(80f)))
        {
            ScanFaceTargets();
        }

        if (GUILayout.Button("Reset All", GUILayout.Width(90f)))
        {
            foreach (FaceTarget target in targets)
            {
                target.Reset();
            }
        }

        blinkHeld = GUILayout.Toggle(blinkHeld, "Hold Blink", GUILayout.Width(100f));
        autoBlink = GUILayout.Toggle(autoBlink, "Auto Blink", GUILayout.Width(100f));
        applyToNearestAvatar = GUILayout.Toggle(applyToNearestAvatar, "Nearest Avatar");
        GUILayout.EndHorizontal();

        GUILayout.Label(selectedRoot != null ? string.Format("Root: {0}", selectedRoot.name) : "Root: none found");
        DrawExpressionControls();
        GUILayout.Label("Filter");
        search = GUILayout.TextField(search ?? string.Empty);

        scroll = GUILayout.BeginScrollView(scroll);
        foreach (FaceTarget target in FilteredTargets())
        {
            DrawTarget(target);
        }
        GUILayout.EndScrollView();
        GUILayout.EndVertical();

        GUI.DragWindow(new Rect(0f, 0f, 10000f, 22f));
    }

    private void DrawExpressionControls()
    {
        GUILayout.BeginVertical(GUI.skin.box);
        GUILayout.BeginHorizontal();
        GUILayout.Label("Name", GUILayout.Width(44f));
        expressionName = GUILayout.TextField(expressionName ?? string.Empty);
        if (GUILayout.Button("Save", GUILayout.Width(58f)))
        {
            SaveExpression();
        }

        if (GUILayout.Button("Refresh", GUILayout.Width(72f)))
        {
            RefreshExpressionFiles();
        }
        GUILayout.EndHorizontal();

        if (!string.IsNullOrEmpty(expressionStatus))
        {
            GUILayout.Label(expressionStatus);
        }

        expressionScroll = GUILayout.BeginScrollView(expressionScroll, GUILayout.Height(150f));
        foreach (string file in expressionFiles)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(Path.GetFileNameWithoutExtension(file), GUILayout.MinWidth(360f));
            if (GUILayout.Button("Load", GUILayout.Width(54f)))
            {
                LoadExpression(file);
            }

            if (GUILayout.Button("Delete", GUILayout.Width(58f)))
            {
                DeleteExpression(file);
                GUILayout.EndHorizontal();
                break;
            }
            GUILayout.EndHorizontal();
        }
        GUILayout.EndScrollView();
        GUILayout.EndVertical();
    }

    private IEnumerable<FaceTarget> FilteredTargets()
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return targets;
        }

        return targets.Where(t => t.DisplayName.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0);
    }

    private void DrawTarget(FaceTarget target)
    {
        GUILayout.BeginVertical(GUI.skin.box);
        GUILayout.BeginHorizontal();
        target.Enabled = GUILayout.Toggle(target.Enabled, "", GUILayout.Width(24f));
        GUILayout.Label(target.DisplayName);
        if (GUILayout.Button("0", GUILayout.Width(28f)))
        {
            target.Reset();
        }
        GUILayout.EndHorizontal();

        if (target.Kind == FaceTargetKind.BlendShape)
        {
            target.Weight = AutoEnableSlider(target, "Weight", target.Weight, 0f, 100f);
        }
        else
        {
            target.Rotation.x = AutoEnableSlider(target, "Rot X", target.Rotation.x, -75f, 75f);
            target.Rotation.y = AutoEnableSlider(target, "Rot Y", target.Rotation.y, -75f, 75f);
            target.Rotation.z = AutoEnableSlider(target, "Rot Z", target.Rotation.z, -75f, 75f);
            target.Position.x = AutoEnableSlider(target, "Move X", target.Position.x, -0.12f, 0.12f);
            target.Position.y = AutoEnableSlider(target, "Move Y", target.Position.y, -0.12f, 0.12f);
            target.Position.z = AutoEnableSlider(target, "Move Z", target.Position.z, -0.12f, 0.12f);
        }

        GUILayout.EndVertical();
    }

    private static float AutoEnableSlider(FaceTarget target, string label, float value, float min, float max)
    {
        float result = Slider(label, value, min, max);
        if (Math.Abs(result - value) > 0.0001f)
        {
            target.Enabled = true;
        }

        return result;
    }

    private static float Slider(string label, float value, float min, float max)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, GUILayout.Width(56f));
        float result = GUILayout.HorizontalSlider(value, min, max);
        GUILayout.Label(result.ToString("0.000"), GUILayout.Width(58f));
        GUILayout.EndHorizontal();
        return result;
    }

    private void ScanFaceTargets()
    {
        targets.Clear();
        selectedRoot = FindAvatarRoot();
        selectedSkinnedMesh = FindFaceMesh(selectedRoot);

        if (selectedRoot != null)
        {
            Transform[] children = selectedRoot.GetComponentsInChildren<Transform>(true);
            foreach (Transform child in children)
            {
                if (child == selectedRoot || !LooksFacial(child.name))
                {
                    continue;
                }

                targets.Add(FaceTarget.ForTransform(child));
            }
        }

        if (selectedSkinnedMesh != null && selectedSkinnedMesh.sharedMesh != null)
        {
            Mesh mesh = selectedSkinnedMesh.sharedMesh;
            for (int i = 0; i < mesh.blendShapeCount; i++)
            {
                string shapeName = mesh.GetBlendShapeName(i);
                if (LooksFacial(shapeName))
                {
                    targets.Add(FaceTarget.ForBlendShape(selectedSkinnedMesh, i, shapeName));
                }
            }
        }

        targets.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase));
        MelonLogger.Msg(string.Format("Scanned {0} facial targets.", targets.Count));
    }

    private void SaveExpression()
    {
        try
        {
            Directory.CreateDirectory(expressionsDirectory);
            string safeName = GetSafeExpressionName(expressionName);
            string path = Path.Combine(expressionsDirectory, safeName + ".femexpr");
            List<string> lines = new List<string>();
            lines.Add("# FacialExpressionsMod expression v1");
            lines.Add("name=" + Encode(expressionName));

            int saved = 0;
            foreach (FaceTarget target in targets)
            {
                if (!target.HasValue())
                {
                    continue;
                }

                lines.Add(target.ToRecordLine());
                saved++;
            }

            File.WriteAllLines(path, lines.ToArray(), Encoding.UTF8);
            expressionStatus = string.Format("Saved {0} targets to {1}", saved, Path.GetFileName(path));
            MelonLogger.Msg(expressionStatus);
            RefreshExpressionFiles();
        }
        catch (Exception ex)
        {
            expressionStatus = "Save failed: " + ex.Message;
            MelonLogger.Error(ex);
        }
    }

    private void LoadExpression(string path)
    {
        try
        {
            if (targets.Count == 0)
            {
                ScanFaceTargets();
            }

            Dictionary<string, ExpressionRecord> records = ReadExpression(path);
            int loaded = 0;
            foreach (FaceTarget target in targets)
            {
                ExpressionRecord record;
                if (!records.TryGetValue(target.Key, out record))
                {
                    continue;
                }

                target.LoadRecord(record);
                loaded++;
            }

            expressionName = Path.GetFileNameWithoutExtension(path);
            expressionStatus = string.Format("Loaded {0} targets from {1}", loaded, Path.GetFileName(path));
            MelonLogger.Msg(expressionStatus);
        }
        catch (Exception ex)
        {
            expressionStatus = "Load failed: " + ex.Message;
            MelonLogger.Error(ex);
        }
    }

    private void DeleteExpression(string path)
    {
        try
        {
            File.Delete(path);
            expressionStatus = "Deleted " + Path.GetFileName(path);
            RefreshExpressionFiles();
        }
        catch (Exception ex)
        {
            expressionStatus = "Delete failed: " + ex.Message;
            MelonLogger.Error(ex);
        }
    }

    private void RefreshExpressionFiles()
    {
        expressionFiles.Clear();
        if (!Directory.Exists(expressionsDirectory))
        {
            return;
        }

        expressionFiles.AddRange(Directory.GetFiles(expressionsDirectory, "*.femexpr").OrderBy(Path.GetFileNameWithoutExtension));
    }

    private static Dictionary<string, ExpressionRecord> ReadExpression(string path)
    {
        Dictionary<string, ExpressionRecord> records = new Dictionary<string, ExpressionRecord>();
        string[] lines = File.ReadAllLines(path, Encoding.UTF8);
        foreach (string line in lines)
        {
            if (string.IsNullOrEmpty(line) || line.StartsWith("#") || line.StartsWith("name="))
            {
                continue;
            }

            ExpressionRecord record;
            if (ExpressionRecord.TryParse(line, out record))
            {
                records[record.Key] = record;
            }
        }

        return records;
    }

    private static string GetSafeExpressionName(string name)
    {
        string result = string.IsNullOrWhiteSpace(name) ? "expression" : name.Trim();
        foreach (char invalid in Path.GetInvalidFileNameChars())
        {
            result = result.Replace(invalid, '_');
        }

        if (result.Length > 64)
        {
            result = result.Substring(0, 64);
        }

        return result;
    }

    internal static string Encode(string value)
    {
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(value ?? string.Empty));
    }

    internal static string Decode(string value)
    {
        return Encoding.UTF8.GetString(Convert.FromBase64String(value));
    }

    private void TryAutoScanAfterLoad()
    {
        if (targets.Count > 0 || autoScanAttempts >= 8 || Time.time < nextAutoScanAt)
        {
            return;
        }

        autoScanAttempts++;
        nextAutoScanAt = Time.time + 2f;
        ScanFaceTargets();
    }

    private Transform FindAvatarRoot()
    {
        Camera camera = Camera.main;
        Vector3 origin = camera != null ? camera.transform.position : Vector3.zero;
        SkinnedMeshRenderer[] meshes = UnityEngine.Object.FindObjectsOfType<SkinnedMeshRenderer>();

        IEnumerable<SkinnedMeshRenderer> candidates = meshes
            .Where(m => m != null && m.rootBone != null)
            .Where(m => !applyToNearestAvatar || Vector3.Distance(origin, m.transform.position) < 8f)
            .OrderBy(m => Vector3.Distance(origin, m.transform.position));

        foreach (SkinnedMeshRenderer mesh in candidates)
        {
            Transform root = ClimbToLikelyAvatarRoot(mesh.rootBone);
            if (root != null && HasFacialNames(root))
            {
                return root;
            }
        }

        return null;
    }

    private SkinnedMeshRenderer FindFaceMesh(Transform root)
    {
        if (root == null)
        {
            return null;
        }

        return root.GetComponentsInChildren<SkinnedMeshRenderer>(true)
            .Where(m => m.sharedMesh != null)
            .OrderByDescending(m => CountFacialBlendShapes(m.sharedMesh))
            .ThenBy(m => Vector3.Distance(root.position, m.transform.position))
            .FirstOrDefault();
    }

    private Transform ClimbToLikelyAvatarRoot(Transform start)
    {
        Transform current = start;
        Transform best = start;
        int steps = 0;

        while (current != null && steps++ < 10)
        {
            string name = current.name.ToLowerInvariant();
            if (name.Contains("player") || name.Contains("avatar") || name.Contains("character") || name.Contains("body"))
            {
                best = current;
            }

            current = current.parent;
        }

        return best;
    }

    private bool HasFacialNames(Transform root)
    {
        return root.GetComponentsInChildren<Transform>(true).Any(t => LooksFacial(t.name))
            || root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(m => m.sharedMesh != null && CountFacialBlendShapes(m.sharedMesh) > 0);
    }

    private int CountFacialBlendShapes(Mesh mesh)
    {
        int count = 0;
        for (int i = 0; i < mesh.blendShapeCount; i++)
        {
            if (LooksFacial(mesh.GetBlendShapeName(i)))
            {
                count++;
            }
        }

        return count;
    }

    private bool LooksFacial(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return false;
        }

        string lower = name.ToLowerInvariant();
        if (excludeTerms.Any(lower.Contains))
        {
            return false;
        }

        return includeTerms.Any(lower.Contains);
    }

    private void UpdateBlink()
    {
        if (!autoBlink)
        {
            return;
        }

        float now = Time.time;
        if (now >= nextBlinkAt)
        {
            blinkUntil = now + 0.12f;
            ScheduleNextBlink();
        }
    }

    private void ScheduleNextBlink()
    {
        nextBlinkAt = Time.time + UnityEngine.Random.Range(2.5f, 6.0f);
    }

    private void ApplyTargets()
    {
        bool blinkActive = blinkHeld || (autoBlink && Time.time < blinkUntil);

        foreach (FaceTarget target in targets)
        {
            target.Apply(blinkActive);
        }
    }
}

internal enum FaceTargetKind
{
    Transform,
    BlendShape
}

internal sealed class FaceTarget
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    public string Key { get; private set; }
    public string DisplayName { get; private set; }
    public FaceTargetKind Kind { get; private set; }
    public bool Enabled { get; set; }
    public Vector3 Rotation;
    public Vector3 Position;
    public float Weight;

    private Transform transform;
    private Quaternion baseLocalRotation;
    private Vector3 baseLocalPosition;
    private SkinnedMeshRenderer renderer;
    private int blendShapeIndex;
    private string lowerName;

    public static FaceTarget ForTransform(Transform transform)
    {
        return new FaceTarget
        {
            DisplayName = string.Format("Bone: {0}", transform.name),
            Key = "T:" + transform.name.ToLowerInvariant(),
            Kind = FaceTargetKind.Transform,
            transform = transform,
            baseLocalRotation = transform.localRotation,
            baseLocalPosition = transform.localPosition,
            lowerName = transform.name.ToLowerInvariant()
        };
    }

    public static FaceTarget ForBlendShape(SkinnedMeshRenderer renderer, int index, string name)
    {
        return new FaceTarget
        {
            DisplayName = string.Format("Shape: {0}", name),
            Key = "B:" + index.ToString(Invariant) + ":" + name.ToLowerInvariant(),
            Kind = FaceTargetKind.BlendShape,
            renderer = renderer,
            blendShapeIndex = index,
            Weight = renderer.GetBlendShapeWeight(index),
            lowerName = name.ToLowerInvariant()
        };
    }

    public void Reset()
    {
        Rotation = Vector3.zero;
        Position = Vector3.zero;
        Weight = 0f;
        Enabled = false;
    }

    public bool HasValue()
    {
        return Enabled
            || Math.Abs(Weight) > 0.0001f
            || Rotation.sqrMagnitude > 0.000001f
            || Position.sqrMagnitude > 0.000001f;
    }

    public string ToRecordLine()
    {
        string[] fields =
        {
            FacialExpressionMod.Encode(Key),
            Enabled ? "1" : "0",
            Weight.ToString(Invariant),
            Rotation.x.ToString(Invariant),
            Rotation.y.ToString(Invariant),
            Rotation.z.ToString(Invariant),
            Position.x.ToString(Invariant),
            Position.y.ToString(Invariant),
            Position.z.ToString(Invariant)
        };

        return string.Join("|", fields);
    }

    public void LoadRecord(ExpressionRecord record)
    {
        Enabled = record.Enabled;
        Weight = record.Weight;
        Rotation = record.Rotation;
        Position = record.Position;
    }

    public void Apply(bool blinkActive)
    {
        if (Kind == FaceTargetKind.Transform)
        {
            if (transform == null)
            {
                return;
            }

            Vector3 blinkRotation = blinkActive && LooksLikeEyelid() ? new Vector3(18f, 0f, 0f) : Vector3.zero;
            transform.localRotation = baseLocalRotation * Quaternion.Euler(Enabled ? Rotation + blinkRotation : blinkRotation);
            transform.localPosition = baseLocalPosition + (Enabled ? Position : Vector3.zero);
            return;
        }

        if (renderer == null)
        {
            return;
        }

        float blinkWeight = blinkActive && LooksLikeBlinkShape() ? 100f : 0f;
        renderer.SetBlendShapeWeight(blendShapeIndex, Mathf.Max(Enabled ? Weight : 0f, blinkWeight));
    }

    private bool LooksLikeEyelid()
    {
        return lowerName.Contains("lid") || lowerName.Contains("blink");
    }

    private bool LooksLikeBlinkShape()
    {
        return lowerName.Contains("blink")
            || lowerName.Contains("eyelid")
            || lowerName.Contains("eye_close")
            || lowerName.Contains("eyeclose");
    }
}

internal sealed class ExpressionRecord
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    public string Key;
    public bool Enabled;
    public float Weight;
    public Vector3 Rotation;
    public Vector3 Position;

    public static bool TryParse(string line, out ExpressionRecord record)
    {
        record = null;
        string[] fields = line.Split('|');
        if (fields.Length != 9)
        {
            return false;
        }

        float weight;
        float rx;
        float ry;
        float rz;
        float px;
        float py;
        float pz;

        if (!float.TryParse(fields[2], NumberStyles.Float, Invariant, out weight)
            || !float.TryParse(fields[3], NumberStyles.Float, Invariant, out rx)
            || !float.TryParse(fields[4], NumberStyles.Float, Invariant, out ry)
            || !float.TryParse(fields[5], NumberStyles.Float, Invariant, out rz)
            || !float.TryParse(fields[6], NumberStyles.Float, Invariant, out px)
            || !float.TryParse(fields[7], NumberStyles.Float, Invariant, out py)
            || !float.TryParse(fields[8], NumberStyles.Float, Invariant, out pz))
        {
            return false;
        }

        try
        {
            record = new ExpressionRecord
            {
                Key = FacialExpressionMod.Decode(fields[0]),
                Enabled = fields[1] == "1",
                Weight = weight,
                Rotation = new Vector3(rx, ry, rz),
                Position = new Vector3(px, py, pz)
            };
            return true;
        }
        catch
        {
            record = null;
            return false;
        }
    }
}
}
