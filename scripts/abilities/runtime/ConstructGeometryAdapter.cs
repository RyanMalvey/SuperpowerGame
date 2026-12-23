using Godot;
using System.Linq;
using SuperpowerGame.Abilities.Data;
using SuperpowerGame.Abilities.Simulation;
namespace SuperpowerGame.Abilities.Runtime;
/// <summary>One convex collider per piece, all owned by one connected rigid body.</summary>
public static class ConstructGeometryAdapter
{
    public static ConvexPolygonShape3D Shape(GeometryPiece piece)=>new() { Points=ConstructGeometryModel.Mesh(piece).Points };
    public static (Shape3D Shape,Mesh Mesh) Create(ConstructGeometry geometry)
    {
        using var surface=new SurfaceTool(); surface.Begin(Mesh.PrimitiveType.Triangles);
        foreach(var piece in geometry.Pieces)
        {
            var mesh=ConstructGeometryModel.Mesh(piece);
            for(int i=0;i<mesh.Triangles.Length;i+=3)
            {
                var a=mesh.Points[mesh.Triangles[i]]; var b=mesh.Points[mesh.Triangles[i+1]]; var c=mesh.Points[mesh.Triangles[i+2]];
                surface.SetNormal((b-a).Cross(c-a).Normalized()); surface.AddVertex(a); surface.AddVertex(c); surface.AddVertex(b);
            }
        }
        // Preserve the explicitly supplied outward normals. Re-generating smooth normals
        // across reversed render winding and unrelated hull faces makes solids look concave.
        // Flat matte faces also make the authored thickness easier to read.
        return(Shape(geometry.Pieces[0]),surface.Commit());
    }
}
