using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    internal sealed partial class StairHall
    {
        private void FitDoor()
        {
            var frame = new ArchitecturalProfiles();
            void Cross(Material finish, float x, float y, float z, float w, float h, float thickness, float r, float roll)
            {
                frame.Panel(finish, new Vector3(DoorX + x, y, z), new Vector3(w, h, thickness), r, roll, Across);
            }
            // Outer trim hides neither the photocell nor the shadow gap at the
            // pocket. A pair of independent jambs leave the cassette open inside.
            Cross(dark, 0, 1.18f, Near - .048f, .096f, 2.36f, .245f, .016f, .005f);
            Cross(rubber, 0, 1.16f, Near + .003f, .008f, 2.32f, .057f, .003f, .002f);
            Cross(dark, 0, 2.51f, DoorZ, 1.329f, .365f, .257f, .039f, .011f);
            foreach (int side in new[] { -1, 1 })
            {
                Cross(dark, side * .089f, 1.17f, Far + .042f, .084f, 2.34f, .084f, .013f, .005f);
                Cross(rubber, side * .045f, 1.158f, Far + .022f, .021f, 2.31f, .006f, .005f, .003f);
                Cross(satin, side * .134f, 1.188f, Near - .04f, .085f, 2.376f, .025f, .018f, .006f);
                Cross(satin, side * .134f, 1.188f, Far + .04f, .085f, 2.376f, .025f, .018f, .006f);
                Cross(bronze, side * .129f, 2.519f, DoorZ, 1.315f, .33f, .037f, .036f, .009f);
                Cross(enamel, side * .148f, 2.581f, DoorZ, 1.286f, .19f, .033f, .024f, .006f);
                Cross(dark, side * .159f, 2.408f, DoorZ, .184f, .071f, .068f, .033f, .014f);
                Cross(light, side * .193f, 2.404f, DoorZ, .079f, .008f, .006f, .003f, .002f);
                foreach (float z in new[] { Near - .04f, Far + .04f })
                    Cross(dark, side * .147f, .074f, z, .085f, .147f, .018f, .011f, .005f);
            }
            Solid("Portal reveal", new Vector3(DoorX - .13f, 0, Near - .096f),
                new Vector3(DoorX + .13f, 2.33f, Near));
            Solid("Operator casing", new Vector3(DoorX - .13f, 2.327f, Near - .096f),
                new Vector3(DoorX + .13f, 3.04f, Far));
            // The threshold is flush: no vertical sill across a walking plane.
            Cross(bronze, 0, .002f, DoorZ, Clear, .005f, .26f, .002f, .001f);
            Cross(rubber, 0, .0045f, DoorZ, Clear, .002f, .019f, .0008f, .0005f);
            frame.Install(hall, "Office door / head, jambs and guide");

            var leaf = new ArchitecturalProfiles();
            void Part(Material finish, float x, float y, float z, float w, float h, float d, float r, float roll)
            {
                leaf.Panel(finish, new Vector3(x, y, z), new Vector3(w, h, d), r, roll, Across);
            }
            const float width = 1.168f, post = .095f, window = width - 2 * post;
            const float bottom = .012f, toe = .334f, head = 2.195f;
            foreach (int sign in new[] { -1, 1 })
            {
                float z = sign * (width - post) * .5f;
                Part(dark, 0, 1.17f, z, post, 2.316f, .048f, .009f, .005f);
                Part(satin, 0, (toe + head) * .5f, sign * (window - .017f) * .5f, .017f,
                    head - toe, .032f, .005f, .003f);
                Part(trim, sign * .025f, .293f, 0, window, .009f, .005f, .004f, .002f);
                Part(bronze, sign * .025f, .139f, 0, window - .028f, .215f, .006f, .012f, .002f);
                // Recessed flush pull and stop; nothing sticks out into the pocket.
                Part(trim, sign * .026f, 1.07f, -.529f, .055f, .322f, .011f, .027f, .004f);
                Part(rubber, sign * .032f, 1.07f, -.529f, .037f, .292f, .005f, .018f, .002f);
                Part(satin, sign * .036f, 1.07f, -.54f, .013f, .237f, .007f, .006f, .003f);
            }
            Part(dark, 0, (bottom + toe) * .5f, 0, window, toe - bottom, .048f, .007f, .004f);
            Part(dark, 0, (head + 2.328f) * .5f, 0, window, 2.328f - head, .048f, .007f, .004f);
            foreach (float y in new[] { toe + .009f, head - .009f })
                Part(satin, 0, y, 0, window - .034f, .018f, .032f, .005f, .003f);
            Part(glass, 0, (toe + head) * .5f, 0, window - .034f, head - toe - .036f, .012f, .011f, .002f);
            // Bronze safety rails make a closed, otherwise clear pane visible
            // from either direction. A single glazing bar supports the handrail.
            Part(dark, 0, 1.013f, 0, window - .033f, .075f, .027f, .006f, .004f);
            foreach (int side in new[] { -1, 1 })
            {
                Part(trim, side * .014f, 1.013f, 0, window - .034f, .016f, .008f, .006f, .002f);
                Part(satin, side * .0065f, 1.464f, 0, window - .034f, .015f, .002f, .004f, .0007f);
            }
            var carriage = leaf.Install(hall, "Office door / glazed pocket leaf");
            carriage.transform.localPosition = new Vector3(DoorX, 0, DoorZ + .031f);
            carriage.AddComponent<StairHallDoor>();
        }
    }
}
