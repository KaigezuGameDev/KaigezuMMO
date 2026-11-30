using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

internal sealed class CharacterPortrait : IDisposable
{
    private const int PreviewLayer = 30;
    private const float DefaultModelZoom = 1.28f;
    private readonly RawImage portrait;
    private readonly bool headOnly;
    private readonly List<Mesh> bakedMeshes = new();
    private GameObject preview;
    private Transform turntable;
    private float rotation;
    private float zoom = DefaultModelZoom;
    private float fittedSize;
    private Camera previewCamera;
    private RenderTexture portraitTexture;

    public CharacterPortrait(RawImage portrait, bool headOnly = false)
    {
        this.portrait = portrait;
        this.headOnly = headOnly;
    }

    public void Rebuild(Transform player)
    {
        ClearPreview();
        preview = new GameObject("Character Portrait Stage");
        preview.transform.position = new Vector3(headOnly ? 30f : 0f, 500f, 0f);
        var animator = player.GetComponentInChildren<Animator>();
        var renderers = !headOnly && animator != null && animator.transform != player
            ? CreateIdleModel(player, animator)
            : CreateSnapshot(player);
        var bounds = new Bounds();
        bool hasBounds = false;
        foreach (var renderer in renderers)
        {
            if (!renderer.enabled)
                continue;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (hasBounds)
                bounds.Encapsulate(renderer.bounds);
            else
            {
                bounds = renderer.bounds;
                hasBounds = true;
            }
        }

        var cameraObject = new GameObject("Character Portrait Camera", typeof(Camera));
        cameraObject.transform.SetParent(preview.transform, false);
        var camera = previewCamera = cameraObject.GetComponent<Camera>();
        Vector3 center = hasBounds ? bounds.center : preview.transform.position;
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
        fittedSize = Mathf.Max(0.7f, bounds.extents.y * 1.18f, bounds.extents.x * 1.65f);
        camera.orthographicSize = headOnly ? .37f : fittedSize / zoom;
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 12f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(22, 34, 51, 255);
        camera.cullingMask = 1 << PreviewLayer;
        if (portraitTexture == null)
        {
            portraitTexture = new RenderTexture(headOnly ? 192 : 384, headOnly ? 192 : 608, 24);
            portrait.texture = portraitTexture;
        }
        camera.targetTexture = portraitTexture;
        if (turntable != null)
            turntable.localRotation = Quaternion.Euler(0, rotation, 0);
    }

    public void Rotate(float degrees)
    {
        if (turntable == null)
            return;
        rotation = Mathf.Repeat(rotation + degrees, 360f);
        turntable.localRotation = Quaternion.Euler(0, rotation, 0);
    }

    public void Zoom(float scroll)
    {
        if (previewCamera == null || headOnly || scroll == 0f)
            return;

        zoom = Mathf.Clamp(zoom * (scroll > 0f ? 1.15f : 1f / 1.15f), .8f, 2f);
        previewCamera.orthographicSize = fittedSize / zoom;
    }

    private Renderer[] CreateIdleModel(Transform player, Animator source)
    {
        preview.SetActive(false);
        turntable = new GameObject("Portrait Rotation").transform;
        turntable.SetParent(preview.transform, false);
        Animator model = UnityEngine.Object.Instantiate(source, turntable, false);
        model.transform.localPosition = player.InverseTransformPoint(source.transform.position);
        model.transform.localRotation = Quaternion.Inverse(player.rotation) * source.transform.rotation;
        foreach (var part in model.GetComponentsInChildren<Transform>(true))
            part.gameObject.layer = PreviewLayer;
        foreach (var behaviour in model.GetComponentsInChildren<MonoBehaviour>(true))
            behaviour.enabled = false;
        model.applyRootMotion = false;
        model.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        model.updateMode = AnimatorUpdateMode.UnscaledTime;
        preview.SetActive(true);
        model.Rebind();
        model.SetBool("Grounded", true);
        model.SetBool("Dashing", false);
        model.SetFloat("MoveX", 0f);
        model.SetFloat("MoveY", 0f);
        model.SetFloat("Sprint", 0f);
        for (int layer = 1; layer < model.layerCount; layer++)
            model.SetLayerWeight(layer, 0f);
        model.Play("Base Layer.Locomotion", 0, 0f);
        model.Update(0f);
        return model.GetComponentsInChildren<Renderer>();
    }

    private Renderer[] CreateSnapshot(Transform player)
    {
        // The small HUD portrait uses a snapshot of the visible meshes.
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
            model.layer = PreviewLayer;
            model.transform.SetParent(preview.transform, false);
            model.transform.localPosition = player.InverseTransformPoint(renderer.transform.position);
            model.transform.localRotation = Quaternion.Inverse(player.rotation) * renderer.transform.rotation;
            var playerScale = player.lossyScale;
            var scale = renderer.transform.lossyScale;
            model.transform.localScale = new Vector3(scale.x / playerScale.x, scale.y / playerScale.y, scale.z / playerScale.z);
            model.GetComponent<MeshFilter>().sharedMesh = mesh;
            var portraitRenderer = model.GetComponent<MeshRenderer>();
            portraitRenderer.sharedMaterials = renderer.sharedMaterials;
        }
        return preview.GetComponentsInChildren<Renderer>();
    }

    public void ClearPreview()
    {
        turntable = null;
        previewCamera = null;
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
