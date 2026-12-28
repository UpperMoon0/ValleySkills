# Valley Skills

Valley Skills adds paged progression to the existing inventory Skills tab in Stardew Valley 1.6.15 with SMAPI 4.5.2. The framework stays out of the way until a provider registers a skill. It only replaces the unmodified SkillsPage type. There is no separate launch screen.

## Using the journal

Open your inventory and choose the portrait tab. Select a skill, scroll or use the arrows to move through levels, or use Go to level and Enter. Use Profile to see the original skill, mastery and wallet view. Future rewards stay hidden until you select Show spoilers. Select a profession twice to confirm a permanent choice. Directional keys navigate levels and skills. Search accepts Latin letters, numbers and spaces.

## Building and installing

Run `dotnet build src -c Release -p:GamePath="path to installed game with SMAPI"`. Extract the generated mod ZIP to Mods. The optional sample folder is a separate content pack containing illustrative unlocks. It does not implement Fault Lines gameplay. Do not put the checks project in your regular Mods folder.

## Registering skills

Use the sample manifest and skills.json as templates. Set ContentPackFor.UniqueID to NsTut.ValleySkills. Each skill has a stable Id, Name, Icon (qualified item ID), MaxLevel, BaseXp, Growth and Rewards keyed by level. Use Farming, Fishing, Foraging, Mining or Combat to extend native skills. Use unique namespaced IDs for new skills. The first provider owns the curve. Conflicting packs are rejected as a unit. MaxLevel zero is open-ended within numeric limits. Levels use signed 32-bit integers and custom XP uses signed 64-bit integers. Growth defaults to 1 for fixed XP per level. Higher values use geometric growth.

A reward has Name, Description and optional Recipe (existing crafting recipe key), Choices (up to two stable IDs mapped to labels) or RequiresChoice (an earlier ID in that skill). The game handles native levels 1–10. The journal computes extra levels from cumulative XP over 15,000 and leaves the base levels and Mastery intact. The Profile button therefore shows native values only. The provider supplies custom XP sources and implements effects for profession IDs. Additional recipe unlocks are permanent.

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
}
```

Register on GameLaunched before opening a save. Award custom XP on the local player's client exactly once. Custom XP and choices live in farmer modData. Only the current farmer is exposed through this API. Install the same packs for each player. Co-op, split screen, localized text input, SpaceCore and controller-only navigation have not been fully tested.

## Developer checks

The checks project is separate from the distributed mod. It starts an unsaved throwaway farm in a dedicated sandbox with only the framework and example pack, exercises the inventory menu and exits the game. A file named manual in the check mod folder disables scripted interaction and leaves the inventory open. Never install it in a normal game.
