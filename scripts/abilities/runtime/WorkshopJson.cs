using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;
using SuperpowerGame.Abilities.Data;
namespace SuperpowerGame.Abilities.Runtime;
/// <summary>Explicit immutable geometry/vector encoding; derived engine properties and
/// arbitrary CLR type names are never serialized or instantiated.</summary>
public static class WorkshopJson
{
    public static JsonSerializerOptions Options { get; }=Create();
    private sealed class Converter<T>(Func<JsonElement,JsonSerializerOptions,T> read,Func<T,object> project):JsonConverter<T>
    {
        public override T Read(ref Utf8JsonReader reader,Type type,JsonSerializerOptions options)
        { using var document=JsonDocument.ParseValue(ref reader); return read(document.RootElement,options); }
        public override void Write(Utf8JsonWriter writer,T value,JsonSerializerOptions options)=>JsonSerializer.Serialize(writer,project(value),options);
    }
    private static JsonSerializerOptions Create()
    {
        var options=new JsonSerializerOptions { WriteIndented=true,MaxDepth=48 };
        options.Converters.Add(new JsonStringEnumConverter(null,false));
        options.Converters.Add(new Converter<Vector3>((e,o)=>{ var a=e.Deserialize<float[]>(o)!; if(a.Length!=3) throw new JsonException(); return new(a[0],a[1],a[2]); },v=>new[]{v.X,v.Y,v.Z}));
        options.Converters.Add(new Converter<Vector2>((e,o)=>{ var a=e.Deserialize<float[]>(o)!; if(a.Length!=2) throw new JsonException(); return new(a[0],a[1]); },v=>new[]{v.X,v.Y}));
        options.Converters.Add(new Converter<Basis>((e,o)=>{ var a=e.Deserialize<Vector3[]>(o)!; if(a.Length!=3) throw new JsonException(); return new(a[0],a[1],a[2]); },b=>new[]{b.X,b.Y,b.Z}));
        options.Converters.Add(new Converter<GeometryHull>((e,o)=>new(e.GetProperty("Points").Deserialize<Vector3[]>(o)!),h=>new { h.Points }));
        options.Converters.Add(new Converter<ClayForm>((e,o)=>new(e.GetProperty("Points").Deserialize<Vector3[]>(o)!),h=>new { h.Points }));
        options.Converters.Add(new Converter<ConstructGeometry>((e,o)=>new(e.GetProperty("Pieces").Deserialize<GeometryPiece[]>(o)!,e.GetProperty("Clay").Deserialize<ClayForm>(o)),g=>new { g.Pieces,g.Clay }));
        options.Converters.Add(new Converter<SpellFlightPath>((e,o)=>new(e.GetProperty("Segments").Deserialize<FlightPathSegment[]>(o)!),p=>new { p.Segments }));
        options.Converters.Add(new Converter<ThreadOutline>((e,o)=>new(e.GetProperty("Kind").Deserialize<ThreadOutlineKind>(o),e.GetProperty("Plane").Deserialize<ThreadPlane>(o),e.GetProperty("Points").Deserialize<Vector2[]>(o)!),p=>new { p.Kind,p.Plane,p.Points }));
        options.Converters.Add(new ActionConverter()); return options;
    }
    private sealed class ActionConverter:JsonConverter<SpellAction>
    {
        private static readonly Type[] Types={typeof(DetonateAction),typeof(PropelAction),typeof(FreezeAction),typeof(ThawAction),typeof(SplitAction),typeof(HardenAction),typeof(PillarAction),typeof(SpikesAction)};
        public override SpellAction Read(ref Utf8JsonReader reader,Type type,JsonSerializerOptions options)
        {
            using var document=JsonDocument.ParseValue(ref reader); var root=document.RootElement;
            string name=root.GetProperty("Action").GetString()!;
            foreach(var candidate in Types) if(candidate.Name==name) return (SpellAction)root.GetProperty("Value").Deserialize(candidate,options)!;
            throw new JsonException("Unknown saved action.");
        }
        public override void Write(Utf8JsonWriter writer,SpellAction value,JsonSerializerOptions options)
        { writer.WriteStartObject(); writer.WriteString("Action",value.GetType().Name); writer.WritePropertyName("Value"); JsonSerializer.Serialize(writer,value,value.GetType(),options); writer.WriteEndObject(); }
    }
}
