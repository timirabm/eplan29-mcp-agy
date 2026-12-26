using System;
using System.Linq;
using Eplan.EplApi.Base;
using Eplan.EplApi.DataModel;
using Eplan.EplApi.DataModel.Graphics;

namespace EplanMcp.Bridge.Eplan.Adapters;

internal static class EplanTextBounds
{
    // EPLAN 2.9.4 only exposes parameterless PropertyPlacement.GetBoundingBox(), which returns
    // coordinates relative to the owning Placement's Location (same frame as PropertyPlacement.Location, see A87).
    // Translate by owner.Location to match EPLAN 2023+ GetBoundingBox(false) absolute page coordinates.
    internal static PointD[] Of(PropertyPlacement placement)
    {
        PointD[] box = placement.GetBoundingBox();
        if (box is null || box.Length == 0)
        {
            return box ?? Array.Empty<PointD>();
        }
        if (placement.Parent is Placement owner)
        {
            PointD origin = owner.Location;
            return box.Select(p => new PointD(p.X + origin.X, p.Y + origin.Y)).ToArray();
        }
        return box;
    }
}
