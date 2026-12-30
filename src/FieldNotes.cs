using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Menus;

namespace ValleySkills;

// Providers can supply a scene capture or an 8 by 5 sprite diagram. No provider callbacks or live world edits during playback.
internal sealed record NoteSprite(string Item, int X, int Y, int Size = 1, string? Texture = null, int Cell = 0, int Pixels = 16, string? Motion = null);
internal sealed record NoteFrame(string Caption, NoteSprite[] Sprites, string? Before = null, string? After = null, string? Scene = null);
internal sealed record FieldNote(string Id, string Title, string Icon, int Level, string Text, NoteFrame[] Frames, bool Hidden = false,
    string? IconTexture = null, int IconCell = 0, string? Hint = null)
{
    internal bool Locked => Frames.Length == 0;
    internal FieldNote Page(string skill, int rank) => Visible(skill, rank) ? this
        : this with { Title = "???", Text = "", Frames = Array.Empty<NoteFrame>() };
    internal string Key(string skill) => ModEntry.Prefix + "Notes/" + skill + "/" + Id;
    internal string Pending(string skill) => ModEntry.Prefix + "PendingNotes/" + skill + "/" + Id;
    internal bool Visible(string skill, int rank) => Level <= rank && (!Hidden || Game1.player.modData.ContainsKey(Key(skill)));
}

internal sealed partial class Journal
{
    private FieldNote[]? pages;
    private int noteIndex, frame;
    private bool paused;
    private double nextFrame;
    private static double Clock => Game1.currentGameTime.TotalGameTime.TotalMilliseconds;
    private bool HasNotes(Skill s) => mod.Notes.TryGetValue(s.Data.Id, out var entries) && entries.Length > 0;

    private void OpenNotes()
    {
        if (expanded < 0) return;
        var skill = rows[expanded];
        if (!HasNotes(skill)) return;
        int rank = Rank(skill);
        var visible = mod.Notes[skill.Data.Id].Select(n => n.Page(skill.Data.Id, rank)).ToArray();
        pages = visible;
        grab = innerGrab = null; entering = false; CancelChoice();
        int target = Array.FindIndex(visible, n => !n.Locked && n.Level == at);
        ChangeNote(target >= 0 ? target : Math.Max(0, Array.FindIndex(visible, n => !n.Locked)));
        hits.Clear();
    }

    private void ChangeNote(int index)
    {
        noteIndex = Math.Clamp(index, 0, pages!.Length - 1);
        frame = 0; paused = pages[noteIndex].Locked; nextFrame = Clock + 2600;
    }
    private void BackToSkills() { pages = null; hits.Clear(); }
    internal static bool TryLeaveNotes()
    {
        if (Game1.activeClickableMenu is not GameMenu menu || menu.GetChildMenu() != null ||
            menu.GetCurrentPage() is not Journal journal)
            return false;
        if(journal.pages!=null) journal.BackToSkills();
        else if(journal.focusedChoice!=null) journal.CancelChoice();
        else if(journal.entering) journal.entering=false;
        else return false;
        return true;
    }
    internal static bool TryHandleController(StardewModdingAPI.SButton button)
    {
        if(Game1.options.gamepadMode==Options.GamepadModes.ForceOff ||
            Game1.activeClickableMenu is not GameMenu menu || menu.GetChildMenu()!=null ||
            menu.GetCurrentPage() is not Journal journal) return false;
        // GameMenu reports its controller controls as unimplemented. The vanilla dispatcher
        // can synthesize a mouse click after A and map other buttons to menu/close keys.
        // Handle our controls exactly once, before those fallback paths.
        var mapped=button switch
        {
            StardewModdingAPI.SButton.ControllerA when journal.pages==null &&
                (journal.entering || journal.focusedChoice!=null || journal.SelectableChoices().Length>0)=>Buttons.A,
            StardewModdingAPI.SButton.ControllerX=>Buttons.X,
            StardewModdingAPI.SButton.ControllerY=>Buttons.Y,
            StardewModdingAPI.SButton.ControllerB when journal.pages!=null || journal.focusedChoice!=null || journal.entering=>Buttons.B,
            StardewModdingAPI.SButton.DPadUp=>Buttons.DPadUp,
            StardewModdingAPI.SButton.DPadDown=>Buttons.DPadDown,
            StardewModdingAPI.SButton.DPadLeft=>Buttons.DPadLeft,
            StardewModdingAPI.SButton.DPadRight=>Buttons.DPadRight,
            _=>(Buttons?)null
        };
        if(mapped==null) return false;
        journal.receiveGamePadButton(mapped.Value);
        return true;
    }
    private void Advance(int amount)
    {
        int count = pages![noteIndex].Frames.Length;
        if (count == 0) return;
        frame = (frame + amount + count) % count;
        nextFrame = Clock + 2600;
    }
    private void TogglePlay() { if (pages![noteIndex].Locked) return; paused = !paused; nextFrame = Clock + 2600; }
    private float Phase => paused ? 1f : Math.Clamp(1f - (float)(nextFrame - Clock) / 2600f, 0f, 1f);

    private void Diagram(NoteFrame scene)
    {
        bool missingScene=false;
        if (scene.Scene is string scenePath && !string.IsNullOrWhiteSpace(scenePath))
        {
            try
            {
                var texture = mod.Helper.GameContent.Load<Texture2D>(scenePath);
                var bounds = Rect(135, 203, 480, 216);
                float scale = Math.Min((float)bounds.Width / texture.Width, (float)bounds.Height / texture.Height);
                int w = (int)(texture.Width * scale), h = (int)(texture.Height * scale);
                b.Draw(texture, new Rectangle(bounds.Center.X - w / 2, bounds.Center.Y - h / 2, w, h), Color.White);
                return;
            }
            catch (Exception ex) when (ex is Microsoft.Xna.Framework.Content.ContentLoadException or ArgumentException)
            {
                missingScene=true;
            }
        }
        const int x = 231, y = 218, u = 36;
        bool comparison=scene.Before!=null && scene.After!=null;
        if (comparison)
        {
            const int left = 137, right = x + 8 * u + 6, gutter = x - left - 6;
            Text("Before", left, 273, gutter, Pale, .9f, true);
            Text(scene.Before!, left, 315, gutter, White, 1, true, true);
            Text("After", right, 273, gutter, Pale, .9f, true);
            Text(scene.After!, right, 315, gutter, new Color(147, 244, 199), 1, true, true);
        }
        if(scene.Sprites.Length==0)
        {
            if(!comparison) Text(missingScene?"Scene unavailable":"No illustration",135,311,480,White,1,true);
            return;
        }
        Point? prior = null;
        foreach (var sprite in scene.Sprites)
        {
            if (sprite.Motion == "wire")
            {
                var end = new Point(x + sprite.X * u + 18, y + sprite.Y * u + 26);
                if (prior is Point from)
                {
                    for (int j = 0; j <= 12; j++)
                    {
                        int dx = from.X + (end.X - from.X) * j / 12;
                        int dy = from.Y + (end.Y - from.Y) * j / 12;
                        Fill(dx - 2, dy - 2, 6, 7, Ink);
                        Fill(dx - 1, dy - 1, 4, 4, Gold);
                    }
                }
                prior = end;
            }
            DrawNoteSprite(sprite, x, y, u);
        }
        var path = scene.Sprites.Where(s => s.Motion == "wire").ToArray();
        if (path.Length > 1)
        {
            float t = Phase * (path.Length - 1);
            int i = Math.Min((int)t, path.Length - 2);
            int dx = x + 18 + (int)(u * MathHelper.Lerp(path[i].X, path[i + 1].X, t - i));
            int dy = y + 26 + (int)(u * MathHelper.Lerp(path[i].Y, path[i + 1].Y, t - i));
            Fill(dx - 5, dy - 1, 11, 3, White);
            Fill(dx - 1, dy - 5, 3, 11, White);
        }
    }
    private void DrawNoteSprite(NoteSprite sprite, int x, int y, int unit, bool silhouette = false)
    {
        var tint = silhouette ? Color.Black : Color.White;
        var box = Rect(x + sprite.X * unit, y + sprite.Y * unit, sprite.Size * unit, sprite.Size * unit);
        float pulse = paused ? 0 : MathF.Sin(Phase * MathF.PI * 4);
        if (sprite.Motion == "bob") box.Y += (int)(pulse * 4);
        void Fallback()
        {
            if (!string.IsNullOrWhiteSpace(sprite.Item))
                DrawNoteSprite(sprite with { Texture = null }, x, y, unit, silhouette);
            else
                Text("?", sprite.X * unit + x, sprite.Y * unit + y + unit / 2, sprite.Size*unit, White, 1, true);
        }
        Texture2D texture;
        Rectangle src;
        if (sprite.Texture is string path && !string.IsNullOrWhiteSpace(path))
        {
            try { texture = mod.Helper.GameContent.Load<Texture2D>(path); }
            catch (Exception ex) when (ex is Microsoft.Xna.Framework.Content.ContentLoadException or ArgumentException)
            {
                Fallback();
                return;
            }
            int size = sprite.Pixels;
            if (sprite.Cell >= texture.Width / size || size > texture.Height)
            {
                Fallback();
                return;
            }
            src = new Rectangle(sprite.Cell * size, 0, size, size);
        }
        else
        {
            var item = ItemRegistry.GetDataOrErrorItem(sprite.Item);
            texture = item.GetTexture();
            src = item.GetSourceRect();
        }
        if (sprite.Motion == "swing")
        {
            int extent = (int)(box.Width / MathF.Sqrt(2));
            box = new Rectangle(box.Center.X, box.Center.Y, extent, extent);
            b.Draw(texture, box, src, tint, pulse * .58f, new Vector2(src.Width / 2f, src.Height / 2f), SpriteEffects.None, 0);
        }
        else b.Draw(texture, box, src, sprite.Motion == "pulse" ? tint * (.82f + pulse * .18f) : tint);
    }
    private void DrawNotes()
    {
        const int left = -148, listWidth = 245, top = 62, spacing = 48, capacity = 9;
        var entries = pages!;
        var note = entries[noteIndex];
        var frames = note.Frames;
        if (!paused && Clock >= nextFrame) Advance(1);
        thumb = bar = Rectangle.Empty;
        Button("<", left, 10, 40, 38, BackToSkills);
        Text(rows[expanded].Data.Name + "  /  Field notes", left + 56, 29, 455, Ink, 1, false, true);
        Text($"{noteIndex + 1} / {entries.Length}", 486, 29, 144, Brown, 1, true);
        Fill(left, 54, 790, 2, Edge);
        int start = Math.Clamp(noteIndex - capacity / 2, 0, Math.Max(0, entries.Length - capacity));
        for (int j = start; j < Math.Min(start + capacity, entries.Length); j++)
        {
            int index = j, y = top + (j - start) * spacing;
            bool hover = Hit(left, y, listWidth, spacing - 2, () => ChangeNote(index));
            if (j == noteIndex || hover) Box(left, y, listWidth, spacing - 2, j == noteIndex ? Green : White, Edge);
            DrawNoteSprite(new NoteSprite(entries[j].Icon, 0, 0, Texture: entries[j].IconTexture, Cell: entries[j].IconCell),
                left + 6, y + 7, 32, entries[j].Locked);
            Text(entries[j].Title, left + 45, y + 23, listWidth - 55, j == noteIndex ? White : Ink, .94f);
        }
        Button("up", left, 498, 42, 30, () => ChangeNote(noteIndex - 1), false, noteIndex > 0);
        Text("Browse", left + 48, 513, 145, Brown, .85f, true);
        Button("down", left + listWidth - 42, 498, 42, 30, () => ChangeNote(noteIndex + 1), false, noteIndex < entries.Length - 1);
        Box(108, 62, 534, 466, Pale, Edge);
        Text(note.Title, 120, 87, 510, Green, 1, true, true);
        if (note.Locked)
        {
            DrawNoteSprite(new NoteSprite(note.Icon, 0, 0, Texture: note.IconTexture, Cell: note.IconCell),
                327, 209, 96, true);
            var skill = rows[expanded];
            Text(note.Level > Rank(skill) ? $"Requires {skill.Data.Name} level {note.Level}" : note.Hint ?? "Undiscovered",
                121, 348, 508, Brown, 1, true);
            return;
        }
        var wrapped = Game1.parseText(note.Text, Game1.smallFont, 492);
        float height = Game1.smallFont.MeasureString(wrapped).Y;
        Text(wrapped, 129, 151, 492, Ink, Math.Min(1, 86 / Math.Max(height, 1)), true);
        bool photo = !string.IsNullOrWhiteSpace(frames[frame].Scene);
        Box(129, photo ? 199 : 214, 492, photo ? 224 : 188, new Color(93, 58, 56), Brown);
        Diagram(frames[frame]);
        Text(frames[frame].Caption, 121, photo ? 442 : 425, 508, Green, 1, true);
        Button("<", 132, 464, 40, 38, () => { paused = true; Advance(-1); });
        Button(paused ? "Play" : "Pause", 182, 464, 105, 38, TogglePlay);
        Text($"{frame + 1} / {frames.Length}", 300, 483, 120, Brown, 1, true);
        Button("Replay", 435, 464, 124, 38, () => ChangeNote(noteIndex));
        Button(">", 569, 464, 40, 38, () => { paused = true; Advance(1); });
    }
    private void NoteKey(Keys key)
    {
        switch (key)
        {
            case Keys.Up: ChangeNote(noteIndex - 1); break;
            case Keys.Down: ChangeNote(noteIndex + 1); break;
            case Keys.Left: paused = true; Advance(-1); break;
            case Keys.Right: paused = true; Advance(1); break;
            case Keys.Space: case Keys.Enter: TogglePlay(); break;
            case Keys.Home: ChangeNote(noteIndex); break;
            case Keys.N: case Keys.Back: case Keys.Escape: BackToSkills(); break;
        }
    }
}
