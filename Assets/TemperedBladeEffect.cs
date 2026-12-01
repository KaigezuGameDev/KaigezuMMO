using UnityEngine;

internal sealed class TemperedBladeEffect : MonoBehaviour
{
    private GameObject bladeAura;
    private Mesh auraMesh;
    private Material auraMaterial;
    private int auraGrade = -1;

    public static bool Apply(Transform sword, int level)
    {
        if (sword == null)
            return false;
        var effect = sword.GetComponent<TemperedBladeEffect>();
        if (effect == null && level > 0)
            effect = sword.gameObject.AddComponent<TemperedBladeEffect>();
        return effect != null && effect.SetLevel(level);
    }

    private bool SetLevel(int level)
    {
        int grade = level > 0 ? (int)ItemTempering.Quality(level) : -1;
        if (grade == auraGrade)
            return false;
        if (grade >= 0 && bladeAura == null && !CreateBladeAura())
            return false;

        if (grade >= 0)
        {
            int profile = AuraProfile(grade);
            if (auraMesh == null || profile != AuraProfile(auraGrade))
            {
                Destroy(auraMesh);
                auraMesh = CreateAuraMesh(profile);
                bladeAura.GetComponent<MeshFilter>().sharedMesh = auraMesh;
            }
            Color color = (ItemQuality)grade switch
            {
                ItemQuality.Fine => new Color(.13f, .86f, .21f),
                ItemQuality.Uncommon => new Color(.10f, .53f, 1f),
                ItemQuality.Rare => new Color(1f, .12f, .57f),
                ItemQuality.Mythic => new Color(.48f, .085f, 1f),
                _ => new Color(1f, .63f, .075f)
            };
            float strength = profile == 2 ? 3.3f : profile == 1 ? 2.7f : 2.12f;
            auraMaterial.SetColor("_Aura", new Color(color.r * strength, color.g * strength, color.b * strength, 1));
        }
        auraGrade = grade;
        if (bladeAura != null)
            bladeAura.SetActive(grade >= 0);
        return true;
    }

    private static int AuraProfile(int grade) => grade == (int)ItemQuality.Legendary ? 2 :
        grade == (int)ItemQuality.Mythic ? 1 : 0;

    private bool CreateBladeAura()
    {
        var shader = Resources.Load<Shader>("TemperedBladeAura");
        if (shader == null)
            return false;
        bladeAura = new GameObject("Аура лезвия", typeof(MeshFilter), typeof(MeshRenderer));
        bladeAura.transform.SetParent(transform, false);
        bladeAura.layer = gameObject.layer;
        auraMaterial = new Material(shader);
        var renderer = bladeAura.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = auraMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return true;
    }

    private static Mesh CreateAuraMesh(int profile)
    {
        // Local outlines of the Berserker greatsword in the blade plane. Higher tiers include the guard.
        (float height, float halfWidth)[] outline = profile switch
        {
            2 => new[] { (.12f, .060f), (.19f, .255f), (.26f, .306f), (.41f, .269f), (.63f, .220f),
                (.86f, .164f), (1.08f, .109f), (1.25f, .063f), (1.44f, .006f) },
            1 => new[] { (.13f, .055f), (.20f, .188f), (.26f, .236f), (.36f, .169f), (.50f, .178f),
                (.72f, .166f), (.92f, .154f), (1.13f, .111f), (1.29f, .067f), (1.42f, .009f) },
            _ => new[] { (.29f, .085f), (.38f, .139f), (.50f, .151f), (.72f, .142f), (.92f, .137f),
                (1.07f, .130f), (1.22f, .092f), (1.34f, .040f), (1.40f, .012f) }
        };
        const int planes = 3;
        int points = outline.Length;
        var vertices = new Vector3[planes * points * 2];
        var uv = new Vector2[vertices.Length];
        var triangles = new int[planes * (points - 1) * 6];
        int triangle = 0;
        for (int plane = 0; plane < planes; plane++)
        {
            Vector3 axis = Quaternion.Euler(0, 60f * plane, 0) * Vector3.right;
            for (int row = 0; row < points; row++)
            {
                int vertex = (plane * points + row) * 2;
                var part = outline[row];
                Vector3 center = Vector3.up * part.height;
                float width = part.halfWidth;
                if (profile > 0 && plane != 0)
                    width *= .55f + .3f * Mathf.InverseLerp(.25f, .7f, part.height);
                vertices[vertex] = center - axis * width;
                vertices[vertex + 1] = center + axis * width;
                float height = Mathf.InverseLerp(outline[0].height, outline[points - 1].height, part.height);
                uv[vertex] = new Vector2(0, height);
                uv[vertex + 1] = new Vector2(1, height);
                if (row == points - 1)
                    continue;
                triangles[triangle++] = vertex;
                triangles[triangle++] = vertex + 2;
                triangles[triangle++] = vertex + 1;
                triangles[triangle++] = vertex + 1;
                triangles[triangle++] = vertex + 2;
                triangles[triangle++] = vertex + 3;
            }
        }
        var mesh = new Mesh { name = "Tempered Blade Profile", vertices = vertices, uv = uv, triangles = triangles };
        mesh.RecalculateBounds();
        return mesh;
    }

    private void OnDestroy()
    {
        Destroy(auraMaterial);
        Destroy(auraMesh);
    }
}
