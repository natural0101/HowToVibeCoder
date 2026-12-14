using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    public sealed partial class LobbyDirectory
    {
        private void FitWestService()
        {
            var furniture = transform.Find("OfficeProps_347");
            if (!furniture) return;

            // Leave a clear approach to the printout, with planting on the
            // two returns instead of directly across the operator's screen.
            PlaceTree("Prop_4_PottedFicus", -10.52f, .12f, -39, .87f);
            PlaceTree("Prop_64_PottedFicus", -12.81f, 3.14f, 52, .78f);
            void PlaceTree(string id, float x, float z, float yaw, float size)
            {
                var plant = furniture.Find(id);
                if (!plant || plant.GetComponentInChildren<Collider>()) return;
                plant.SetPositionAndRotation(new Vector3(x, 0, z), Quaternion.Euler(0, yaw, 0));
                plant.localScale = Vector3.one * size;
            }

            var copier = furniture.Find("Prop_182_XeroxPhotocopier");
            if (copier && copier.TryGetComponent<MeshFilter>(out var filter))
                FitOutputTray(filter);

            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                if (root.name != "Floor1_Architecture") continue;
                FitStaffHeader(root.transform);
                break;
            }
        }

        private void FitStaffHeader(Transform architecture)
        {
            var door = architecture.Find("WestStaffDoor");
            var wall = architecture.Find("WallBay_7_west_atrium_partition");
            if (!door || !wall) return;
            foreach (Transform print in wall)
            {
                if (print.name != "prop_poster_frame" || print.position.x > wall.position.x) continue;
                // The original print is buried in the steel leaf. Hang it on
                // the adjacent stone panel, clear of the brass sconce.
                print.position = new Vector3(-9.7205f, 2.155f, 10.505f);
            }

            var wing = transform.Find("Floor1_ZoneArchPlaques/WestOfficeWingPlaque");
            if (wing) wing.position = new Vector3(wing.position.x, 3.775f, door.position.z);
            foreach (Transform sign in architecture)
            {
                if (sign.name != "decal_door_service" || (sign.position - door.position).sqrMagnitude > 11f) continue;
                var crown = new ArchitecturalProfiles();
                // Local +Z points into the partition. The return sits on the
                // door head and the front insert bears on the existing sign.
                crown.Panel(_shell, new Vector3(0, -.012f, .13f), new Vector3(2.32f, .462f, .242f), .069f, .009f);
                crown.Panel(_trim, new Vector3(0, -.012f, .011f), new Vector3(2.282f, .416f, .012f), .059f, .005f);
                crown.Panel(_ink, new Vector3(0, -.012f, .007f), new Vector3(2.257f, .394f, .01f), .052f, .004f);
                crown.Install(sign, "Staff entrance transom");
                break;
            }
        }

        private void FitOutputTray(MeshFilter filter)
        {
            var original = filter.sharedMesh;
            if (!original || !original.isReadable || original.vertexCount != 17629 ||
                original.subMeshCount != 13) return;

            // The six sheets, struts and sliding guides project into the
            // adjacent cabinet. Collect complete parts, including seams split
            // by the lightmap unwrap. No vertex order or submesh changes.
            var points = original.vertices;
            var order = original.triangles;
            var tray = new HashSet<Vector3>();
            foreach (var point in points)
                if (point.x > .64f) tray.Add(point);
            if (tray.Count == 0) return;
            int previous;
            do
            {
                previous = tray.Count;
                for (int i = 0; i < order.Length; i += 3)
                {
                    var a = points[order[i]];
                    var b = points[order[i + 1]];
                    var c = points[order[i + 2]];
                    if (!tray.Contains(a) && !tray.Contains(b) && !tray.Contains(c)) continue;
                    tray.Add(a);
                    tray.Add(b);
                    tray.Add(c);
                }
            } while (previous != tray.Count);

            var normals = original.normals;
            var tangents = original.tangents;
            for (int i = 0; i < points.Length; ++i)
            {
                if (tray.Contains(points[i]))
                {
                    if (points[i].x < .58f) return;
                    // Half turn to the free side, above the bypass-door lip.
                    points[i] = new Vector3(-points[i].x, points[i].y + .122f, -points[i].z);
                    normals[i].x *= -1;
                    normals[i].z *= -1;
                    if (i < tangents.Length)
                    {
                        tangents[i].x *= -1;
                        tangents[i].z *= -1;
                    }
                }
                // Clear the side of the rack by 22 mm. Keep the existing
                // station, solid collision, and interaction shape in place.
                points[i].x -= .11f;
            }
            var fitted = Instantiate(original);
            _owned.Add(fitted);
            fitted.name = "West copier with right-hand output";
            fitted.vertices = points;
            fitted.normals = normals;
            if (tangents.Length != 0) fitted.tangents = tangents;
            fitted.RecalculateBounds();
            filter.sharedMesh = fitted;
        }
    }
}
