using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;
using SurfaceKind = CoOpHorror.Editor.ElecMoleSurfaces.SurfaceKind;

namespace CoOpHorror.Editor
{
    // Architectural trim, so a room reads as a built room and not as boxes (user feedback 2026-11-29: "looks like a
    // Roblox map"): skirting boards at the foot of every wall, a cornice under the ceiling, casings round every
    // doorway, and in homes a wooden wainscot (panelled lower metre with a dado rail) like R.E.P.O.'s manor.
    //
    // Reusable by any level builder: Apply(parent, walls, styleAt, wallHeight) looks at every wall box under the
    // given roots (by name: Wall*, Partition*, CorridorWall*, *CorridorWall; lintels: Lintel*), asks styleAt for the
    // room each face looks into and adds the trim as thin world-UV boxes without colliders (paths, decals and
    // physics are unchanged).
    public static class ElecMoleTrim
    {
        public enum Style { None, Home, Office, Industrial }

        private const float SkirtHeight = 0.13f, SkirtDepth = 0.025f;
        private const float CorniceHeight = 0.1f, CorniceDepth = 0.05f;
        private const float WainscotHeight = 1.05f, PanelDepth = 0.018f;
        private const float CasingWidth = 0.09f, CasingDepth = 0.03f;

        private static bool IsWall(string n) => n.StartsWith("Wall") || n.StartsWith("Partition") || n.StartsWith("CorridorWall") || n.EndsWith("CorridorWall");

        public static int Apply(Transform parent, IEnumerable<Transform> roots, Func<Vector3, Style> styleAt, float wallHeight)
        {
            Physics.SyncTransforms();
            var walls = new List<BoxCollider>();
            var lintels = new List<Renderer>();
            foreach (var root in roots)
            {
                foreach (var c in root.GetComponentsInChildren<BoxCollider>()) if (IsWall(c.name)) walls.Add(c);
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>()) if (r.name.StartsWith("Lintel")) lintels.Add(r);
            }
            var made = 0;
            foreach (var wall in walls)
            {
                var b = wall.bounds;
                var alongX = b.size.x >= b.size.z;
                var axis = alongX ? Vector3.right : Vector3.forward;
                var across = alongX ? Vector3.forward : Vector3.right;
                var length = alongX ? b.size.x : b.size.z;
                var halfThick = (alongX ? b.size.z : b.size.x) / 2f;
                var doorTop = wall.name.StartsWith("Partition") ? 2.6f : 3.2f;
                // the two ends: open (a doorway) when no other wall touches them
                var openEnds = new List<float>();
                foreach (var end in new[] { -1f, 1f })
                {
                    var p = b.center + axis * (length / 2f + 0.06f) * end;
                    var touching = false;
                    foreach (var c in Physics.OverlapBox(new Vector3(p.x, 1.2f, p.z), new Vector3(0.04f, 0.5f, 0.04f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                        if (c != wall && IsWall(c.name)) { touching = true; break; }
                    if (!touching) openEnds.Add(end);
                }
                foreach (var side in new[] { -1f, 1f })
                {
                    var normal = across * side;
                    var face = new Vector3(b.center.x, 0f, b.center.z) + normal * halfThick;
                    var style = styleAt(face + normal * 0.6f);
                    if (style == Style.None) continue;
                    // a face pressed against something solid (another wall, the outside) gets nothing
                    if (Physics.CheckBox(face + normal * 0.25f + Vector3.up * 2f, new Vector3(0.1f, 0.3f, 0.1f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                        && !HasOpenSpace(face, normal)) continue;
                    var size = alongX ? new Vector3(length, 1f, 1f) : new Vector3(1f, 1f, length);
                    made += Strip(parent, "Trim_Skirting", face, normal, size, 0f, style == Style.Home ? 0.16f : SkirtHeight, SkirtDepth + (style == Style.Home ? PanelDepth : 0f),
                        style == Style.Home ? SurfaceKind.TrimWood : style == Style.Office ? SurfaceKind.TrimPaint : SurfaceKind.WallConcrete);
                    if (style != Style.Industrial)
                        made += Strip(parent, "Trim_Cornice", face, normal, size, wallHeight - CorniceHeight, CorniceHeight, CorniceDepth,
                            style == Style.Home ? SurfaceKind.TrimWood : SurfaceKind.TrimPaint);
                    if (style == Style.Home)
                    {
                        made += Strip(parent, "Trim_Wainscot", face, normal, size, 0f, WainscotHeight, PanelDepth, SurfaceKind.WallPanel);
                        made += Strip(parent, "Trim_DadoRail", face, normal, size, WainscotHeight - 0.02f, 0.06f, PanelDepth + 0.025f, SurfaceKind.TrimWood);
                    }
                    // door casings on this face, at every open end of the wall
                    if (style == Style.Industrial) continue;
                    foreach (var end in openEnds)
                    {
                        var at = face + axis * (length / 2f - CasingWidth / 2f) * end;
                        var casing = alongX ? new Vector3(CasingWidth, 1f, 1f) : new Vector3(1f, 1f, CasingWidth);
                        made += Strip(parent, "Trim_Casing", at, normal, casing, 0f, doorTop + CasingWidth, CasingDepth,
                            style == Style.Home ? SurfaceKind.TrimWood : SurfaceKind.TrimPaint);
                    }
                }
            }
            // head casings under every lintel, on both faces
            foreach (var lintel in lintels)
            {
                var b = lintel.bounds;
                var alongX = b.size.x >= b.size.z;
                var across = alongX ? Vector3.forward : Vector3.right;
                var halfThick = (alongX ? b.size.z : b.size.x) / 2f;
                var length = (alongX ? b.size.x : b.size.z) + CasingWidth * 2f;
                foreach (var side in new[] { -1f, 1f })
                {
                    var normal = across * side;
                    var face = new Vector3(b.center.x, 0f, b.center.z) + normal * halfThick;
                    var style = styleAt(face + normal * 0.6f);
                    if (style == Style.None || style == Style.Industrial) continue;
                    var size = alongX ? new Vector3(length, 1f, 1f) : new Vector3(1f, 1f, length);
                    made += Strip(parent, "Trim_HeadCasing", face, normal, size, b.min.y, CasingWidth, CasingDepth,
                        style == Style.Home ? SurfaceKind.TrimWood : SurfaceKind.TrimPaint);
                }
            }
            return made;
        }

        private static bool HasOpenSpace(Vector3 face, Vector3 normal) =>
            !Physics.Raycast(face + normal * 0.05f + Vector3.up * 1.5f, normal, 0.5f, ~0, QueryTriggerInteraction.Ignore);

        // A strip lying on the wall face: size gives its length along the wall (the other two are overridden),
        // from height bottom up by height, standing out by depth.
        private static int Strip(Transform parent, string name, Vector3 face, Vector3 normal, Vector3 size, float bottom, float height, float depth, SurfaceKind kind)
        {
            var s = new Vector3(Mathf.Abs(normal.x) > 0.5f ? depth : size.x, height, Mathf.Abs(normal.z) > 0.5f ? depth : size.z);
            var center = face + normal * (depth / 2f) + Vector3.up * (bottom + height / 2f);
            var go = ElecMoleSurfaces.Box(parent, name, parent.InverseTransformPoint(center), s, kind);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return 1;
        }
    }
}
