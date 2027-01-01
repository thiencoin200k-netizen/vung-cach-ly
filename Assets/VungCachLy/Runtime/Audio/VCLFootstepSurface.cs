using UnityEngine;
using VungCachLy.Core;

namespace VungCachLy.Audio
{
    /// <summary>
    /// Attachable surface marker and resolver converting colliders, renderer materials,
    /// Vietnamese/English naming conventions, and zone coordinates into canonical footstep tags.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VCLFootstepSurface : MonoBehaviour
    {
        public string surfaceTag = "concrete";

        public VCLSurfaceType SurfaceType
        {
            get { return TagToSurfaceType(NormalizeSurfaceTag(surfaceTag)); }
        }

        public static string Resolve(GameObject hitObject, Vector3 worldPos)
        {
            if (hitObject != null)
            {
                var marker = hitObject.GetComponentInParent<VCLFootstepSurface>();
                if (marker != null && !string.IsNullOrWhiteSpace(marker.surfaceTag))
                    return NormalizeSurfaceTag(marker.surfaceTag);

                string matched;
                if (TryMatchKeyword(hitObject.name, out matched))
                    return matched;

                var renderer = hitObject.GetComponent<Renderer>();
                if (renderer == null)
                    renderer = hitObject.GetComponentInParent<Renderer>();

                if (renderer != null)
                {
                    Material[] mats = renderer.sharedMaterials;
                    if (mats != null)
                    {
                        for (int i = 0; i < mats.Length; i++)
                        {
                            if (mats[i] != null && TryMatchKeyword(mats[i].name, out matched))
                                return matched;
                        }
                    }
                    if (renderer.sharedMaterial != null && TryMatchKeyword(renderer.sharedMaterial.name, out matched))
                        return matched;
                }
            }

            // Zone Y/XZ fallback aligned with Apartment 0603, balcony, Floor 6 hallway, and Basement B1.
            if (worldPos.y < -1f)
                return "concrete";
            if (worldPos.y > 15f && worldPos.x >= 0f)
                return "terrazzo";
            if (worldPos.y > 15f && worldPos.x < -6.7f)
                return "tile";
            if (worldPos.y > 15f)
                return "wood";
            return "concrete";
        }

        public static string NormalizeSurfaceTag(string raw)
        {
            string matched;
            if (TryMatchKeyword(raw, out matched))
                return matched;

            return EventIdToTag(VCLAudioCatalog.GetFootstepEventId(raw));
        }

        static bool TryMatchKeyword(string raw, out string tag)
        {
            tag = null;
            if (string.IsNullOrWhiteSpace(raw))
                return false;

            string s = raw.Trim().ToLowerInvariant();

            if (s.Contains("puddle") || s.Contains("water") || s.Contains("nuoc") || s.Contains("nước")
                || s.Contains("vung") || s.Contains("vũng"))
            {
                tag = "puddle";
                return true;
            }
            if (s.Contains("terrazzo") || s.Contains("balcony") || s.Contains("ban cong") || s.Contains("ban công"))
            {
                tag = "terrazzo";
                return true;
            }
            if (s.Contains("0603 • sàn") || s.Contains("0603 • san") || s.Contains("wood")
                || s.Contains("parquet") || s.Contains("walnut") || s.Contains("go") || s.Contains("gỗ"))
            {
                tag = "wood";
                return true;
            }
            if (s.Contains("gachbong") || s.Contains("gach") || s.Contains("gạch") || s.Contains("porcelain")
                || s.Contains("tile") || s.Contains("ceramic") || s.Contains("sảnh") || s.Contains("sanh")
                || ContainsWord(s, "wc"))
            {
                tag = "tile";
                return true;
            }
            if (s.Contains("metal") || s.Contains("steel") || s.Contains("iron") || s.Contains("grate")
                || s.Contains("stair") || s.Contains("thep") || s.Contains("thép") || s.Contains("sat")
                || s.Contains("sắt") || s.Contains("kim loai") || s.Contains("kim loại"))
            {
                tag = "metal";
                return true;
            }
            if (s.Contains("concrete") || s.Contains("be tong") || s.Contains("bê tông")
                || s.Contains("ramp") || s.Contains("doc") || s.Contains("dốc") || ContainsWord(s, "b1"))
            {
                tag = "concrete";
                return true;
            }

            return false;
        }

        static bool ContainsWord(string text, string word)
        {
            int idx = text.IndexOf(word, System.StringComparison.Ordinal);
            while (idx >= 0)
            {
                bool leftOk = idx == 0 || !char.IsLetterOrDigit(text[idx - 1]);
                int end = idx + word.Length;
                bool rightOk = end >= text.Length || !char.IsLetterOrDigit(text[end]);
                if (leftOk && rightOk)
                    return true;
                idx = text.IndexOf(word, idx + 1, System.StringComparison.Ordinal);
            }
            return false;
        }

        static string EventIdToTag(string eventId)
        {
            switch (eventId)
            {
                case VCLAudioCatalog.FootstepWood: return "wood";
                case VCLAudioCatalog.FootstepTile: return "tile";
                case VCLAudioCatalog.FootstepTerrazzo: return "terrazzo";
                case VCLAudioCatalog.FootstepPuddle: return "puddle";
                case VCLAudioCatalog.FootstepMetal: return "metal";
                default: return "concrete";
            }
        }

        static VCLSurfaceType TagToSurfaceType(string tag)
        {
            switch (tag)
            {
                case "wood": return VCLSurfaceType.Wood;
                case "tile": return VCLSurfaceType.Tile;
                case "terrazzo": return VCLSurfaceType.Terrazzo;
                case "puddle": return VCLSurfaceType.Puddle;
                case "metal": return VCLSurfaceType.Metal;
                default: return VCLSurfaceType.Concrete;
            }
        }
    }
}
