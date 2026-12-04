using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeliveryService.Woong.Ch4
{
    /// <summary>
    /// 중간 보스(박진웅의 오른팔) 회피 시 캐릭터의 현재 포즈를 메쉬 스냅샷으로 베이크해
    /// 반투명 잔상으로 남기고 서서히 사라지게 만드는 이펙트 컴포넌트.
    /// </summary>
    public sealed class Ch4AfterimageEffect : MonoBehaviour
    {
        private readonly List<Mesh> bakedMeshes = new List<Mesh>();
        private Material instanceMaterial;
        private float lifetime = 0.45f;
        private float elapsed;
        private Color baseColor;

        public static void Spawn(GameObject source, Color tint, float duration = 0.45f)
        {
            if (source == null) return;

            var root = new GameObject("Ch4_AfterimageGhost");
            root.transform.position = Vector3.zero;
            root.transform.rotation = Quaternion.identity;

            var fx = root.AddComponent<Ch4AfterimageEffect>();
            fx.lifetime = Mathf.Max(0.1f, duration);
            fx.baseColor = tint;
            fx.BuildFrom(source, tint);
        }

        private void BuildFrom(GameObject source, Color tint)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            instanceMaterial = new Material(shader);
            ConfigureTransparentMaterial(instanceMaterial, tint);

            var skinnedRenderers = source.GetComponentsInChildren<SkinnedMeshRenderer>(false);
            foreach (var smr in skinnedRenderers)
            {
                if (smr == null || !smr.enabled || smr.sharedMesh == null) continue;
                var baked = new Mesh();
                smr.BakeMesh(baked, true);
                bakedMeshes.Add(baked);

                var piece = new GameObject("Ghost_" + smr.name);
                piece.transform.SetParent(transform, false);
                piece.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                piece.transform.localScale = Vector3.one;

                var mf = piece.AddComponent<MeshFilter>();
                mf.sharedMesh = baked;
                var mr = piece.AddComponent<MeshRenderer>();
                mr.sharedMaterial = instanceMaterial;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            // 스킨드 메쉬가 없는 장식/무기 메쉬도 잔상에 포함
            var meshFilters = source.GetComponentsInChildren<MeshFilter>(false);
            foreach (var mfSrc in meshFilters)
            {
                if (mfSrc == null || mfSrc.sharedMesh == null) continue;
                var mrSrc = mfSrc.GetComponent<MeshRenderer>();
                if (mrSrc == null || !mrSrc.enabled) continue;

                var piece = new GameObject("GhostMesh_" + mfSrc.name);
                piece.transform.SetParent(transform, false);
                piece.transform.SetPositionAndRotation(mfSrc.transform.position, mfSrc.transform.rotation);
                piece.transform.localScale = mfSrc.transform.lossyScale;

                var mf = piece.AddComponent<MeshFilter>();
                mf.sharedMesh = mfSrc.sharedMesh;
                var mr = piece.AddComponent<MeshRenderer>();
                mr.sharedMaterial = instanceMaterial;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }

        private static void ConfigureTransparentMaterial(Material mat, Color color)
        {
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent + 50;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / lifetime);
            if (instanceMaterial != null)
            {
                Color c = baseColor;
                c.a = baseColor.a * (1f - t) * (1f - t);
                if (instanceMaterial.HasProperty("_BaseColor")) instanceMaterial.SetColor("_BaseColor", c);
                if (instanceMaterial.HasProperty("_Color")) instanceMaterial.SetColor("_Color", c);
            }

            if (elapsed >= lifetime)
            {
                Destroy(gameObject);
            }
        }

        private void OnDestroy()
        {
            foreach (var mesh in bakedMeshes)
            {
                if (mesh != null) Destroy(mesh);
            }
            bakedMeshes.Clear();
            if (instanceMaterial != null) Destroy(instanceMaterial);
        }
    }
}

