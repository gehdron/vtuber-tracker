using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Newtonsoft.Json;

[Serializable]
public class FrameData
{
    public int frame;
    public float timestamp_ms;
    public Dictionary<string, float> face_blendshapes;
    public HeadTransform head_transform;
}

[Serializable]
public class HeadTransform
{
    public float[] position;
    public float[] matrix; // 16 floats, row-major 4x4
}

public class TrackingDataLoader : MonoBehaviour
{
    [Header("Setup")]
    public string jsonFileName = "tracking_data.json";
    public SkinnedMeshRenderer faceMesh;   // drag your VRM avatar's face mesh here
    public Transform headBone;             // drag the avatar's head bone here (optional)
    public float playbackFps = 30f;

    [Header("Smoothing")]
    [Range(0f, 1f)] public float smoothing = 0.5f; // 0 = no smoothing, closer to 1 = smoother/laggier

    private List<FrameData> frames;
    private Dictionary<string, int> blendShapeIndexMap;
    private float playbackTimer;
    private int currentFrameIndex;
    private Dictionary<string, float> currentSmoothedWeights = new Dictionary<string, float>();

    void Start()
    {
        LoadTrackingData();
        BuildBlendShapeIndexMap();
    }

    void LoadTrackingData()
    {
        string path = Path.Combine(Application.dataPath, "../../python-tracker/output", jsonFileName);
        if (!File.Exists(path))
        {
            Debug.LogError($"Tracking data not found at: {path}");
            return;
        }

        string json = File.ReadAllText(path);
        frames = JsonConvert.DeserializeObject<List<FrameData>>(json);
        Debug.Log($"Loaded {frames.Count} frames of tracking data.");
    }

    // Maps ARKit blendshape names (from MediaPipe) -> this avatar's Fcl_ shape name(s).
    // Some ARKit shapes combine into one Fcl shape; list multiple Fcl targets
    // where useful and they'll all receive the same weight.
    private static readonly Dictionary<string, string[]> ArkitToFcl = new Dictionary<string, string[]>
    {
        // Eyes
        { "eyeblinkleft",  new[] { "Fcl_EYE_Close_L" } },
        { "eyeblinkright", new[] { "Fcl_EYE_Close_R" } },
        { "eyewideleft",   new[] { "Fcl_EYE_Surprised" } },
        { "eyewideright",  new[] { "Fcl_EYE_Surprised" } },

        // Eyebrows
        { "browinnerup",      new[] { "Fcl_BRW_Surprised" } },
        { "browdownleft",     new[] { "Fcl_BRW_Angry" } },
        { "browdownright",    new[] { "Fcl_BRW_Angry" } },
        { "browouterupleft",  new[] { "Fcl_BRW_Fun" } },
        { "browouterupright", new[] { "Fcl_BRW_Fun" } },

        // Jaw / mouth open
        { "jawopen",   new[] { "Fcl_MTH_A", "Fcl_MTH_Large" } },
        { "mouthclose",new[] { "Fcl_MTH_Close" } },

        // Mouth shape / visemes (rough approximation)
        { "mouthsmileleft",  new[] { "Fcl_MTH_Joy" } },
        { "mouthsmileright", new[] { "Fcl_MTH_Joy" } },
        { "mouthfrownleft",  new[] { "Fcl_MTH_Sorrow" } },
        { "mouthfrownright", new[] { "Fcl_MTH_Sorrow" } },
        { "mouthpucker",     new[] { "Fcl_MTH_U" } },
        { "mouthfunnel",     new[] { "Fcl_MTH_O" } },
        { "mouthstretchleft",  new[] { "Fcl_MTH_I" } },
        { "mouthstretchright", new[] { "Fcl_MTH_I" } },
    };

    void BuildBlendShapeIndexMap()
    {
        blendShapeIndexMap = new Dictionary<string, int>();
        if (faceMesh == null || faceMesh.sharedMesh == null) return;

        var mesh = faceMesh.sharedMesh;
        for (int i = 0; i < mesh.blendShapeCount; i++)
        {
            string shapeName = mesh.GetBlendShapeName(i);
            blendShapeIndexMap[shapeName] = i; // keep exact Fcl_ casing, no ToLower here
        }
    }

    void Update()
    {
        if (frames == null || frames.Count == 0) return;

        playbackTimer += Time.deltaTime;
        float frameDuration = 1f / playbackFps;

        if (playbackTimer >= frameDuration)
        {
            playbackTimer = 0f;
            currentFrameIndex = (currentFrameIndex + 1) % frames.Count; // loop playback
        }

        ApplyFrame(frames[currentFrameIndex]);
    }

    void ApplyFrame(FrameData data)
    {
        if (data.face_blendshapes != null && faceMesh != null)
        {
            foreach (var kvp in data.face_blendshapes)
            {
                string arkitKey = kvp.Key.ToLower();
                float targetWeight = kvp.Value * 100f;

                if (!ArkitToFcl.TryGetValue(arkitKey, out string[] fclTargets))
                    continue; // no mapping defined for this ARKit shape yet — skip it

                foreach (string fclName in fclTargets)
                {
                    float previous = currentSmoothedWeights.TryGetValue(fclName, out var prev) ? prev : 0f;
                    float smoothed = Mathf.Lerp(targetWeight, previous, smoothing);
                    currentSmoothedWeights[fclName] = smoothed;

                    if (blendShapeIndexMap.TryGetValue(fclName, out int index))
                        faceMesh.SetBlendShapeWeight(index, smoothed);
                }
            }
        }

        if (data.head_transform != null && data.head_transform.matrix != null && headBone != null)
        {
            Matrix4x4 m = new Matrix4x4();
            for (int i = 0; i < 16; i++)
                m[i / 4, i % 4] = data.head_transform.matrix[i];

            Quaternion rotation = m.rotation;
            headBone.localRotation = rotation;
        }
    }
    

    // Call this once in the editor (e.g. via a context menu) to print
    // which blendshape names your avatar actually has, so you can compare
    // against MediaPipe's ARKit names and fix mismatches.
    [ContextMenu("Log Available BlendShapes")]
    void LogBlendShapes()
    {
        if (faceMesh == null || faceMesh.sharedMesh == null) return;
        var mesh = faceMesh.sharedMesh;
        for (int i = 0; i < mesh.blendShapeCount; i++)
            Debug.Log($"[{i}] {mesh.GetBlendShapeName(i)}");
    }
}