"""The city kit's vehicles (Matt, 2026-11-09: too boxy, sharp corners): rounded, modern forms. Every body is one side-profile polygon
(curved boot, raked rear glass, rounded roof, sloping screen and bonnet, rounded nose) extruded across the width and bevelled
with 4 segments, so every panel edge and the plan-view corners are rounded; glass is an inset curved panel; wheels have a tyre with a
rounded shoulder, a steel rim, a hub and a dark wheel arch. Pivot: bottom-left (rear) at ground, +X forward, centred on Y.
Collision profiles (x, height) are derived from the same outline (profile_of) and written to CityKit2_profiles.json.
Three of them (Veh_Sedan, Veh_Van, Veh_CityBus) match the length and heights of the original Wreck_Car, Wreck_Van and Wreck_Bus so
they can replace them in the levels without moving any collision."""
from kit_common import Piece


def build(P, PROFILES):
    def wheels(p, W, xs, r=0.34, wid=0.26, missing=()):
        for i, x in enumerate(xs):
            for s in (-1, 1):
                if (i, s) in missing:
                    continue
                y = s * (W / 2 - wid / 2 + 0.01)
                p.cyl((x, s * (W / 2 + 0.006), r + 0.04), r + 0.13, 0.02, "City2_SteelDark", axis="y", verts=18)
                p.cyl((x, y, r), r, wid, "City2_Rubber", axis="y", verts=18, bevel=0.04)
                p.cyl((x, y + s * 0.05, r), r * 0.62, wid, "City2_Steel", axis="y", verts=14)
                p.cyl((x, y + s * 0.1, r), r * 0.2, wid * 0.7, "City2_SteelDark", axis="y", verts=8)

    def body(p, pts, W, paint, bevel=0.1):
        p.prism(pts, -W / 2, W / 2, paint, bevel=bevel)

    def glass(p, pts, W):
        p.prism(pts, -W / 2 - 0.07, W / 2 + 0.07, "City2_Glass", bevel=0.02)

    def details(p, L, W, belt, nose_z, door_x, roof_x):
        for s in (-1, 1):
            for x in door_x:
                p.box((x, s * (W / 2 + 0.006), belt - 0.25), (0.012, 0.01, 0.55), "City2_HazardBlack", bevel=0)
                p.box((x + 0.25, s * (W / 2 + 0.01), belt - 0.18), (0.16, 0.02, 0.03), "City2_Steel", bevel=0.005)
            p.box((roof_x, s * (W / 2 + 0.03), belt + 0.05), (0.16, 0.1, 0.1), "City2_PaintGrey", bevel=0.03)
            p.box((L - 0.03, s * (W / 2 - 0.3), nose_z + 0.1), (0.1, 0.3, 0.12), "City2_LampAmber", bevel=0.04)
            p.box((0.03, s * (W / 2 - 0.28), belt - 0.18), (0.08, 0.26, 0.1), "City2_LampRed", bevel=0.03)
        p.box((L - 0.01, 0, nose_z - 0.1), (0.06, W * 0.45, 0.14), "City2_HazardBlack", bevel=0.02)
        p.box((L + 0.02, 0, 0.5), (0.16, W * 0.88, 0.14), "City2_SteelDark", bevel=0.05)
        p.box((-0.02, 0, 0.5), (0.16, W * 0.88, 0.14), "City2_SteelDark", bevel=0.05)
        p.box((L / 2, 0, 0.36), (L - 0.5, W - 0.3, 0.16), "City2_SteelDark", bevel=0.02)

    def sedan_pts(L, cab0, cab1, roof, belt):
        return [(0.0, 0.42), (0.0, belt - 0.12), (0.18, belt + 0.02), (cab0, belt + 0.04), (cab0 + 0.4, roof - 0.12), (cab0 + 0.7, roof - 0.01),
                (cab1 - 0.9, roof), (cab1 - 0.45, roof - 0.14), (cab1, belt + 0.06), (L - 0.8, belt - 0.02), (L - 0.2, belt - 0.14),
                (L, belt - 0.34), (L, 0.42)]

    def sedan_glass(cab0, cab1, roof, belt):
        return [(cab0 + 0.42, belt + 0.1), (cab0 + 0.62, roof - 0.12), (cab1 - 0.95, roof - 0.1), (cab1 - 0.55, belt + 0.1)]

    def profile_of(pts):
        top = [(round(x, 2), round(z, 2)) for x, z in pts if z > 0.45]
        return [(0, 0)] + top + [(round(max(x for x, _ in pts), 2), 0)]

    def car(name, L, W, cab0, cab1, roof, belt, paint, wheel_xs, extra=None, missing=()):
        p = Piece(name, seg=4)
        pts = sedan_pts(L, cab0, cab1, roof, belt)
        body(p, pts, W, paint)
        glass(p, sedan_glass(cab0, cab1, roof, belt), W - 0.08)
        wheels(p, W, wheel_xs, missing=missing)
        details(p, L, W, belt, belt - 0.34, (cab0 + 0.3, (cab0 + cab1) / 2 + 0.2), cab1 - 0.7)
        if extra:
            extra(p, L, W, roof, belt)
        P.append(p.finish())
        PROFILES[name] = profile_of(pts)

    def van(name, L, W, pts, glass_pts, paint, wheel_xs, belt, extra=None, door_x=(4.4,), roof_x=4.8):
        p = Piece(name, seg=4)
        body(p, pts, W, paint, bevel=0.14)
        glass(p, glass_pts, W - 0.1)
        wheels(p, W, wheel_xs, r=0.38, wid=0.3)
        details(p, L, W, belt, 0.95, door_x, roof_x)
        if extra:
            extra(p, L, W)
        P.append(p.finish())
        PROFILES[name] = profile_of(pts)

    def truck(name, L, W, cab_pts, cab_glass, body_pts, paint, body_paint, wheel_xs, extra=None):
        p = Piece(name, seg=4)
        p.prism([(0, 0.4), (0, 0.9), (L, 0.9), (L, 0.4)], -W / 2 + 0.1, W / 2 - 0.1, "City2_SteelDark", bevel=0.05)
        body(p, cab_pts, W, paint, bevel=0.14)
        glass(p, cab_glass, W - 0.1)
        if body_pts:
            body(p, body_pts, W, body_paint, bevel=0.14)
        wheels(p, W, wheel_xs, r=0.42, wid=0.32)
        nose = max(x for x, _ in cab_pts)
        details(p, nose, W, 1.5, 1.0, (), nose - 1.0)
        if extra:
            extra(p, L, W)
        P.append(p.finish())
        PROFILES[name] = profile_of((body_pts or []) + cab_pts)

    # ---- extras ----
    def x_taxi(p, L, W, roof, belt):
        p.box((2.0, 0, roof + 0.1), (0.7, 0.28, 0.18), "City2_LampAmber", bevel=0.06)
        for i in range(8):
            for s in (-1, 1):
                p.box((0.6 + i * 0.4, s * (W / 2 + 0.012), belt - 0.22), (0.2, 0.01, 0.14), "City2_HazardBlack" if i % 2 == 0 else "City2_PaintYellow", bevel=0)

    def x_cruiser(p, L, W, roof, belt):
        p.box((2.2, -0.3, roof + 0.06), (0.25, 0.5, 0.1), "City2_LampRed", bevel=0.03)
        p.box((2.2, 0.3, roof + 0.06), (0.25, 0.5, 0.1), "City2_LampBlue", bevel=0.03)
        p.box((2.2, 0, roof + 0.0), (0.3, 1.2, 0.05), "City2_SteelDark", bevel=0.02)
        for s in (-1, 1):
            p.box((2.4, s * (W / 2 + 0.012), belt - 0.25), (2.6, 0.01, 0.34), "City2_PaintBlue", bevel=0.01)

    def x_ambulance(p, L, W):
        for s in (-1, 1):
            p.box((2.0, s * (W / 2 + 0.012), 1.3), (3.8, 0.01, 0.18), "City2_PaintRed", bevel=0.005)
            p.box((2.0, s * (W / 2 + 0.012), 2.0), (0.6, 0.01, 0.16), "City2_PaintRed", bevel=0.005)
            p.box((2.0, s * (W / 2 + 0.012), 2.0), (0.16, 0.01, 0.6), "City2_PaintRed", bevel=0.005)
        p.box((4.3, -0.45, 3.0), (0.3, 0.35, 0.12), "City2_LampRed", bevel=0.04)
        p.box((4.3, 0.45, 3.0), (0.3, 0.35, 0.12), "City2_LampBlue", bevel=0.04)

    def x_garbage(p, L, W):
        for x in (0.3, 1.1, 1.9, 2.7, 3.5, 4.3):
            p.box((x, 0, 3.22), (0.07, W * 0.99, 0.07), "City2_SteelDark", bevel=0.02)
        p.rod((-0.1, 0.9, 1.0), (-0.55, 0.9, 2.1), 0.06, "City2_SteelDark")
        p.rod((-0.1, -0.9, 1.0), (-0.55, -0.9, 2.1), 0.06, "City2_SteelDark")
        p.box((2.6, -W / 2 - 0.012, 2.1), (3.0, 0.01, 0.5), "City2_PaintWhite", bevel=0.01)

    def x_container(p, L, W):
        for i in range(14):
            for s in (-1, 1):
                p.box((0.5 + i * 0.44, s * (W / 2 + 0.012), 2.15), (0.1, 0.03, 2.4), "City2_SteelDark", bevel=0.01)
        p.box((0.05, 0, 2.15), (0.06, 2.0, 2.2), "City2_SteelDark", bevel=0.01)

    car("Veh_Hatchback", 3.9, 1.75, 0.55, 3.35, 1.55, 0.98, "City2_PaintBlue", (0.85, 3.05))
    car("Veh_Taxi", 4.7, 1.82, 0.9, 3.7, 1.58, 0.98, "City2_PaintYellow", (0.95, 3.7), extra=x_taxi, missing=[(1, 1)])
    car("Veh_Cruiser", 5.0, 1.9, 0.95, 3.85, 1.56, 0.98, "City2_PaintWhite", (1.0, 3.9), extra=x_cruiser)
    car("Veh_Sedan", 4.2, 1.8, 0.7, 3.4, 1.5, 0.95, "City2_PaintGrey", (0.9, 3.3))          # replaces Wreck_Car
    van("Veh_Ambulance", 5.8, 2.1,
        [(0, 0.42), (0, 2.7), (0.25, 2.95), (4.25, 2.95), (4.6, 2.6), (5.15, 1.75), (5.55, 1.55), (5.8, 1.35), (5.8, 0.42)],
        [(4.4, 1.85), (4.6, 2.55), (4.9, 2.35), (5.3, 1.8)], "City2_PaintWhite", (1.15, 4.5), 1.55, extra=x_ambulance, door_x=(4.5,), roof_x=4.8)
    van("Veh_Van", 6.4, 2.1,
        [(0, 0.42), (0, 2.45), (0.2, 2.62), (4.5, 2.62), (4.9, 2.35), (5.45, 1.75), (6.0, 1.5), (6.4, 1.3), (6.4, 0.42)],
        [(4.95, 1.82), (5.1, 2.3), (5.35, 2.18), (5.6, 1.78)], "City2_PaintGrey", (1.2, 5.2), 1.5, door_x=(5.1,), roof_x=5.2)   # replaces Wreck_Van
    truck("Veh_GarbageTruck", 7.6, 2.5,
          [(5.2, 0.9), (5.2, 2.5), (5.55, 2.78), (6.45, 2.78), (6.95, 2.35), (7.3, 1.8), (7.6, 1.5), (7.6, 0.9)],
          [(5.55, 1.7), (5.7, 2.55), (6.4, 2.55), (6.85, 1.95), (6.9, 1.7)],
          [(0.0, 1.0), (0.0, 3.05), (0.3, 3.3), (4.6, 3.3), (5.1, 3.0), (5.1, 1.0)], "City2_PaintGreen", "City2_PaintGreen", (1.3, 3.2, 6.3), extra=x_garbage)
    truck("Veh_FlatbedContainer", 9.2, 2.5,
          [(7.0, 0.9), (7.0, 2.45), (7.3, 2.72), (8.2, 2.72), (8.7, 2.3), (9.0, 1.75), (9.2, 1.5), (9.2, 0.9)],
          [(7.3, 1.65), (7.4, 2.5), (8.15, 2.5), (8.6, 1.9), (8.7, 1.65)],
          [(0.0, 0.95), (0.0, 3.4), (6.6, 3.4), (6.6, 0.95)], "City2_PaintGrey", "City2_Rust", (1.2, 2.5, 7.2, 8.4), extra=x_container)
    p = Piece("Veh_CityBus", seg=4)      # replaces Wreck_Bus (10 x 2.7)
    bus_pts = [(0, 0.45), (0, 2.45), (0.3, 2.78), (9.5, 2.78), (9.85, 2.5), (10.0, 2.0), (10.0, 0.45)]
    body(p, bus_pts, 2.5, "City2_PaintBlue", bevel=0.16)
    for i in range(6):
        glass(p, [(0.8 + i * 1.45, 1.55), (0.85 + i * 1.45, 2.5), (1.95 + i * 1.45, 2.5), (2.0 + i * 1.45, 1.55)], 2.4)
    glass(p, [(9.2, 1.1), (9.35, 2.5), (9.85, 2.35), (9.95, 1.1)], 2.4)
    wheels(p, 2.5, (1.8, 8.3), r=0.5, wid=0.34)
    details(p, 10.0, 2.5, 1.5, 1.0, (3.1, 6.8), 9.2)
    for s in (-1, 1):
        p.box((5.0, s * 1.261, 0.95), (9.4, 0.01, 0.12), "City2_PaintYellow", bevel=0)
    P.append(p.finish())
    PROFILES["Veh_CityBus"] = profile_of(bus_pts)
