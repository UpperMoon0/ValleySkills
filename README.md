# Valley Skills

Valley Skills replaces the entire inventory Skills page inside the existing game menu in Stardew Valley 1.6.15 with SMAPI 4.5.2. The framework stays out of the way until a provider registers a skill or supplies Field Notes for an existing skill. It only replaces the unmodified SkillsPage type. There is no separate launch screen.

## Inventory controls

Open the portrait tab. The page draws the farmer portrait, town progress, Mastery and seasonal artwork with the game’s sprites. Each row shows ten levels at a time and the number on the right is the full rank. Click a skill name to expand or collapse the row, or select an individual segment to inspect a level. Hover a row for XP and profession bonuses. A scrollbar appears when the list exceeds five rows or the expanded panel needs more room. Use the wheel, arrows, track or draggable thumb. Scrolling a selected skill out of view closes its details.

Scroll over the expanded segments to move by ten levels, or click the range and type a level followed by Enter. Current returns to your permanent rank. Arrow keys move between skills and levels. Click a profession twice to confirm. With the keyboard or controller, press Enter or A on an unlocked choice level to focus the choices, then use arrows or the D-pad to select and press Enter or A twice to confirm. Escape or X cancels without choosing. Future reward details stay hidden unless ShowLockedRewards is enabled in config.json.

Each group of ten levels shares a color across skills. Ruby, gold, emerald, blue, violet and orange repeat every 60 levels. Each earned level fills one slot, replacing its previous color. At rank 12 the first two slots are gold and the remaining eight stay ruby. A white sparkle marks an earned profession milestone.

Select a level for its bonuses, crafting and cooking recipes, and profession. Hover an entry for more information. Each row groups related entries. Use the mouse wheel inside the details or drag the small scrollbar to see more rows. Profession rows highlight the chosen option. Vanilla choices are made overnight. Level 10 shows the options for the selected level 5 path, or both paths while that choice is pending. Vanilla entries use the game's loaded recipe requirements and translated level-up bonuses.

## Field notes

Select a skill and click **Notes** to browse its illustrated guides. The button appears for skills with registered guides. Undiscovered entries show black silhouettes and `???`. Their text, pictures and playback controls appear only after you meet the level and discovery requirements. Press N or controller Y on the expanded row to open it and again to return. Browse with the wheel or up and down. Left and right step through a guide. Space or controller X pauses or resumes playback. Home replays it. Reading a guide never spends materials or changes a map.

## Building and installing

Run `dotnet build src -c Release -p:GamePath="path to installed game with SMAPI"`. Extract the generated mod ZIP to Mods. The optional sample folder is a separate content pack containing illustrative unlocks. It does not implement Fault Lines gameplay. Do not put the checks project in your regular Mods folder.

## Registering skills

Use the sample manifest and skills.json as templates. Set ContentPackFor.UniqueID to NsTut.ValleySkills. Each skill has a stable Id, Name, Icon (qualified item ID), MaxLevel, BaseXp, Growth and Rewards keyed by level. Use Farming, Fishing, Foraging, Mining or Combat to extend native skills. Use unique namespaced IDs for new skills. The first provider owns the curve. Conflicting packs are rejected as a unit. MaxLevel zero is open-ended within numeric limits. Levels use signed 32-bit integers and custom XP uses signed 64-bit integers. Growth defaults to 1 for fixed XP per level. Higher values use geometric growth; cumulative XP thresholds are rounded to the nearest whole XP (ties to even) before applying individual cost overrides.

An optional `"XpPerLevel": { "11": 1200, "12": 1800 }` sets the XP cost to earn each listed level. For Mining this puts level 11 at 16,200 total XP and level 12 at 18,000. Other levels retain their original individual costs. Vanilla levels 1–10 are fixed. Custom skills can override costs starting at level 1. Costs must be positive integers. Changing costs in an existing pack changes the rank calculated from saved XP.

The detail bar measures the selected level only. Completed levels show a full bar. The next level shows partial progress and later levels start empty. Locked levels also show the total XP remaining across all intervening levels.

A reward has Name, Description and optional Recipe (existing crafting recipe key), Choices (up to two stable IDs mapped to labels) or RequiresChoice (an earlier ID in that skill). Use Icon for the reward's qualified item ID and Extras for additional entries with Name, Icon and optional Description. These fields describe effects supplied by the provider. The game handles native levels 1–10. The journal computes extra levels from cumulative XP over 15,000 and leaves the base levels and Mastery intact. The displayed rank uses permanent XP. Temporary level bonuses appear on hover. The provider supplies custom XP sources and implements effects for profession IDs. Additional recipe unlocks are permanent.

## SMAPI API

Access the mod with `Helper.ModRegistry.GetApi<ISkills>("NsTut.ValleySkills")`. Define your own public interface with these signatures.

```cs
public interface ISkills {
    void RegisterSkill(string json, string provider);
    string[] GetSkillIds();
    int GetLevel(string id);
    long GetExperience(string id);
    string? GetChoice(string id, int level);
    bool AddExperience(string id, int amount);
    void RegisterFieldNotes(string id, string json);
    bool DiscoverFieldNote(string id, string noteId);
}
```

Register on GameLaunched before opening a save. Award custom XP on the local player's client exactly once. Custom XP and choices live in farmer modData. Only the current farmer is exposed through this API. Install the same packs for each player. Co-op, split screen, SpaceCore and controller-only navigation have not been fully tested.

### Registering illustrated lessons

Call `RegisterFieldNotes` after registering the skill with a JSON array of entries. Use a stable, unique note ID per skill. A hidden entry requires both the specified level and a call to `DiscoverFieldNote` on that farmer. Discovery returns true only the first time. Call it on the observing farmer's screen, even if their skill is still below the required level. A pending notice stays with that farmer until the entry is readable and they are free to play. Simultaneous discoveries share one HUD message. An optional spoiler-free `Hint` appears when the farmer has reached the level but has yet to find the entry.

```json
[{
  "Id": "example.survey",
  "Title": "Prospecting",
  "Icon": "(T)Pickaxe",
  "Level": 12,
  "Hidden": true,
  "Text": "Inspect a rock with your pickaxe.",
  "Frames": [
    {"Caption":"Find a rock.", "Sprites":[{"Item":"(O)390","X":3,"Y":2}]},
    {"Caption":"Survey it.", "Sprites":[{"Item":"(T)Pickaxe","X":3,"Y":2,"Motion":"bob"}]}
  ]
}]
```

Use `IconTexture` and `IconCell` to display a custom note icon from a horizontal strip of 16 × 16 sprites. Cells start at zero. Keep `Icon` as a fallback item ID.

For a screenshot, set `Scene` to the game content asset name returned by `Helper.ModContent.GetInternalAssetName(path).BaseName` and supply `Sprites: []`. The journal fits the image into 480 × 216 without stretching. Optional sprites provide a fallback.

Sprites draw in order on an 8 by 5 grid starting at zero. A sprite uses a qualified Item ID or a game content Texture name with a horizontal Cell index and Pixels per square cell (default 16). Size is the displayed width in grid cells. Optional Motion values include bob, swing, pulse and wire. Wire connects points in draw order. A frame can include Before and After labels, including comparison-only frames with an empty sprite array. Caption-only frames may omit optional artwork. Fault Lines provides a working example in UpperFaults.Notes.cs.

## Developer checks

The checks project is separate from the distributed mod. It starts an unsaved throwaway farm in a dedicated sandbox with only the framework and example pack, exercises the inventory menu and exits the game. A file named manual in the check mod folder disables scripted interaction and leaves the inventory open. Never install it in a normal game.
