namespace SuperpowerGame.Abilities.Data;
public sealed record LoadoutArchive(string Name,ElementKind Element,SpellDefinition?[] Slots);
public sealed record DraftArchive(int Loadout,int Slot,SpellDefinition Definition,SpellSetupChoices Setup,bool Edited=false);
public sealed record GeometryArchive(string Name,ConstructGeometry Geometry);
/// <summary>Versioned authoring state only: no compiled stats, live entities, wallets or scene nodes.</summary>
public sealed record WorkshopArchive(int Version,int SelectedLoadout,int SelectedSlot,
    LoadoutArchive[] Loadouts,DraftArchive[] Drafts,SavedSpellEntry[] Spells,GeometryArchive[] Geometry);
