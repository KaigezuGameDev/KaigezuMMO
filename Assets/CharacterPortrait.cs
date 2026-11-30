using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

internal sealed class CharacterPortrait : IDisposable
{
    private readonly RawImage portrait;
    private readonly bool headOnly;
    private readonly List<Mesh> bakedMeshes = new();
    private GameObject preview;
    private RenderTexture portraitTexture;

    public CharacterPortrait(RawImage portrait, bool headOnly = false)
    {
        this.portrait = portrait;
        this.headOnly = headOnly;
    }

    public void Rebuild(Transform player)
    {
        ClearPreview();
        // Render a snapshot of the visible meshes, without duplicating the player or its scripts.
        preview = new GameObject("Character Portrait Stage");
        preview.transform.position = new Vector3(headOnly ? 30f : 0f, 500f, 0f);
        const int previewLayer = 30;
        var bounds = new Bounds();
        bool hasBounds = false;
        foreach (var renderer in player.GetComponentsInChildren<Renderer>())
        {
            if (!renderer.enabled)
                continue;
            Mesh mesh;
            if (renderer is SkinnedMeshRenderer skinned)
            {
                mesh = new Mesh();
                skinned.BakeMesh(mesh);
                bakedMeshes.Add(mesh);
            }
            else if (renderer.TryGetComponent<MeshFilter>(out var filter))
                mesh = filter.sharedMesh;
            else
                continue;
            if (mesh == null)
                continue;

            var model = new GameObject(renderer.name, typeof(MeshFilter), typeof(MeshRenderer));
            model.layer = previewLayer;
            model.transform.SetParent(preview.transform, false);
            model.transform.localPosition = player.InverseTransformPoint(renderer.transform.position);
            model.transform.localRotation = Quaternion.Inverse(player.rotation) * renderer.transform.rotation;
            var playerScale = player.lossyScale;
            var scale = renderer.transform.lossyScale;
            model.transform.localScale = new Vector3(scale.x / playerScale.x, scale.y / playerScale.y, scale.z / playerScale.z);
            model.GetComponent<MeshFilter>().sharedMesh = mesh;
            var portraitRenderer = model.GetComponent<MeshRenderer>();
            portraitRenderer.sharedMaterials = renderer.sharedMaterials;
            portraitRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Bounds part = portraitRenderer.bounds;
            if (hasBounds) bounds.Encapsulate(part);
            else { bounds = part; hasBounds = true; }
        }

        var cameraObject = new GameObject("Character Portrait Camera", typeof(Camera));
        cameraObject.transform.SetParent(preview.transform, false);
        var camera = cameraObject.GetComponent<Camera>();
        Vector3 center = hasBounds ? bounds.center : preview.transform.position;
        var animator = player.GetComponentInChildren<Animator>();
        if (headOnly)
        {
            var head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            center = head != null
                ? preview.transform.TransformPoint(player.InverseTransformPoint(head.position)) + Vector3.up * .05f
                : center + Vector3.up * (bounds.extents.y * .72f);
        }
        camera.transform.position = center + (headOnly ? new Vector3(.35f, .05f, 3f) : new Vector3(1.9f, .25f, 5f));
        camera.transform.LookAt(center);
        camera.orthographic = true;
        camera.orthographicSize = headOnly ? .37f : Mathf.Max(0.7f, bounds.extents.y * 1.18f, bounds.extents.x * 1.65f);
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 12f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(22, 34, 51, 255);
        camera.cullingMask = 1 << previewLayer;
        if (portraitTexture == null)
        {
            portraitTexture = new RenderTexture(headOnly ? 192 : 384, headOnly ? 192 : 608, 24);
            portrait.texture = portraitTexture;
        }
        camera.targetTexture = portraitTexture;
    }

    public void ClearPreview()
    {
        if (preview != null)
        {
            preview.SetActive(false);
            UnityEngine.Object.Destroy(preview);
            preview = null;
        }
        foreach (var mesh in bakedMeshes)
            UnityEngine.Object.Destroy(mesh);
        bakedMeshes.Clear();
    }

    public void Dispose()
    {
        ClearPreview();
        if (portraitTexture != null)
        {
            portraitTexture.Release();
            UnityEngine.Object.Destroy(portraitTexture);
        }
    }
}
