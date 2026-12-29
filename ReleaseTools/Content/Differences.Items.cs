using System.Text.Json;
using System.Text.RegularExpressions;
using SteambirdsShared;

namespace SteambirdsReleaseTools;

// Building the rows: from what the content engine found, and from git for the release side.
internal sealed partial class Differences
{
    private sealed partial class Context
    {
        private readonly Differences _owner;
        private readonly HashSet<string> _current;

        public Context(Differences owner, EngineReport engine, List<string> current)
        {
            _owner = owner;
            _current = new HashSet<string>(current, StringComparer.OrdinalIgnoreCase);
            ReadDungeonNames();
            ReadBrains(engine.NoTestCopy);
        }

        private string Project(string rel) => Path.Combine(_owner.ServerFolder, rel);
        private string Test(string rel) => Path.Combine(_owner.TestFolder, rel);

        // ------------------------------------------------------------------ project against testing copy

        public DiffItem? FromEngine(EngineItem found)
        {
            var status = found.State switch
            {
                "ProjectChanged" => "stale",
                "TestChanged" => "testEdited",
                "BothChanged" => "both",
                "NewInTest" => "onlyTest",
                "RemovedInProject" => "removed",
                "DeletedInTest" => "deletedInTest",
                _ => null,
            };
            if (status == null) return null;

            var item = New(found.Rel, status);
            item.Engine = found;
            bool inProject = File.Exists(Project(found.Rel)), inTest = File.Exists(Test(found.Rel));
            var shown = status is "stale" or "deletedInTest" ? Project(found.Rel) : inTest ? Test(found.Rel) : Project(found.Rel);
            var meta = Read(found.Rel, ReadFile(shown));
            Fill(item, meta);

            var engineActions = found.Actions ?? [];
            var conflicts = found.Conflicts ?? [];
            item.Actions = status switch
            {
                "stale" => ["update", "keep"],
                "testEdited" or "both" => ["toProject", "useProject", "keep"],
                "onlyTest" => conflicts.Count > 0 ? ["toProject", "replaceRemove", "keep", "removeTest"] : ["toProject", "keep", "removeTest"],
                // deleting is only offered first for a file you did not change
                "removed" => found.Untouched ? ["removeTest", "toProject", "keep"] : ["keep", "removeTest", "toProject"],
                _ => ["restore", "removeProject", "keep"],
            };
            item.Update = status == "stale" || (status == "removed" && found.Untouched);

            if (item.Type == "config" && inProject && inTest) Settings(item, found);

            item.Actions = item.Actions.Where(a => a is "update" or "addKeys" or "keep" || engineActions.Contains(a)).ToList();

            // What is worth knowing before choosing.
            foreach (var conflict in conflicts) item.Warnings.Add(new DiffWarning { Code = "conflict", Rel = conflict.Rel, Why = conflict.Code, Detail = conflict.Detail });
            if (found.Needs?.Count > 0) item.Warnings.Add(new DiffWarning { Code = "needs", List = found.Needs });
            if (found.AlsoNew?.Count > 0) item.Warnings.Add(new DiffWarning { Code = "alsoNew", List = found.AlsoNew });
            if (found.Uses?.Count > 0)
            {
                item.Warnings.Add(new DiffWarning { Code = "uses", List = found.Uses, Detail = meta.Id });
                if (found.Uses.Contains("dungeons.json", StringComparer.OrdinalIgnoreCase)) item.Warnings.Add(new DiffWarning { Code = "dungeonsUses" });
            }
            if (found.EditedSince) item.Warnings.Add(new DiffWarning { Code = "editedSince" });
            if (item.Kind is "AI" or "formation" or "behavior" && meta.Valid && meta.MadeBy.Length == 0 && status != "deletedInTest")
                item.Warnings.Add(new DiffWarning { Code = "noMadeBy" });
            if (!meta.Valid && item.Kind != "settings file") item.Warnings.Add(new DiffWarning { Code = "invalid" });
            if (item.Type == "config" && item.Actions.Contains("toProject")) item.Warnings.Add(new DiffWarning { Code = "settings" });

            if (status == "onlyTest" && item.Type == "ai" && conflicts.Count > 0) item.Twin = Twin(found.Rel, meta, conflicts[0].Rel);
            return item;
        }

        // A settings file is compared key by key: keys the testing copy lacks make it old, whatever else you changed there.
        private void Settings(DiffItem item, EngineItem found)
        {
            using var test = Jsonc.Parse(ReadFile(Test(item.Rel)));
            using var project = Jsonc.Parse(ReadFile(Project(item.Rel)));
            if (test == null || project == null) return;
            var rows = Jsonc.Compare(test.RootElement, project.RootElement);
            item.Keys = Rows(rows);
            bool untouched = found.State == "ProjectChanged";
            if (rows.Count == 0)
            {
                item.Status = "comments";
                item.Actions = untouched ? ["update", "keep"] : ["useProject", "keep"];
                item.Update = untouched;
            }
            else if (rows.Any(r => r.Before == null))
            {
                item.Status = "stale";
                item.Actions = untouched ? ["update", "keep"] : ["addKeys", "toProject", "useProject", "keep"];
                item.Update = true;
            }
        }

        public DiffItem NewInProject(string rel)
        {
            var item = New(rel, "onlyProject");
            Fill(item, Read(rel, ReadFile(Project(rel))));
            item.Actions = ["update", "keep"];
            item.Update = true;
            return item;
        }

        public DiffItem? FromText(TextDifference text)
        {
            var status = text.State switch
            {
                "New" => "onlyProject",
                "ProjectChanged" => "stale",
                "TestChanged" => "testEdited",
                "NewInTest" => "onlyTest",
                _ => null,
            };
            if (status == null) return null;
            var item = New(text.Rel, status);
            Fill(item, Read(text.Rel, ReadFile(status is "onlyTest" or "testEdited" ? Test(text.Rel) : Project(text.Rel))));
            item.Actions = status switch
            {
                "onlyProject" or "stale" => ["update", "keep"],
                "testEdited" => ["toProject", "useProject", "keep"],
                _ => ["toProject", "keep", "removeTest"],
            };
            item.Update = status is "onlyProject" or "stale";
            return item;
        }

        // ------------------------------------------------------------------ project against the last release

        public DiffItem? FromRelease(string rel)
        {
            bool now = _current.Contains(rel);
            var atTag = _owner._atTag.TryGetValue(rel, out var blob);
            if (now && atTag && Same(Project(rel), blob!)) return null;
            if (!now && !atTag) return null;

            var item = New(rel, !atTag ? "added" : now ? "changed" : "gone");
            var old = atTag && _owner._blobTexts.TryGetValue(blob!, out var text) ? text : null;
            Fill(item, Read(rel, now ? ReadFile(Project(rel)) : old));
            item.Actions = now ? ["open", "reveal"] : [];
            if (item.Type == "config" && now && atTag)
            {
                using var before = Jsonc.Parse(old);
                using var after = Jsonc.Parse(ReadFile(Project(rel)));
                if (before != null && after != null) item.Keys = Rows(Jsonc.Compare(before.RootElement, after.RootElement));
            }
            return item;
        }

        // ------------------------------------------------------------------ both sides

        private DiffItem New(string rel, string status)
        {
            var kind = Kind(rel);
            bool inProject = File.Exists(Project(rel)), inTest = File.Exists(Test(rel));
            var item = new DiffItem { Rel = rel, Status = status, Kind = kind, Type = TypeOf(kind), Signature = Hash(Project(rel)) + "|" + Hash(Test(rel)) };
            item.Lights["project"] = inProject ? "yes" : "no";
            item.Lights["test"] = !inTest ? "no"
                : !inProject || GitContent.Is(File.ReadAllBytes(Test(rel)), Blob(File.ReadAllBytes(Project(rel)))) ? "yes"
                : status == "stale" ? "old" : "edited";
            item.Lights["release"] = !_owner._atTag.TryGetValue(rel, out var blob) ? "no"
                : (inProject ? Same(Project(rel), blob) : inTest && Same(Test(rel), blob)) ? "yes" : "old";
            return item;
        }

        // The blob id of a file as git would store it, to compare two files line endings aside.
        private static string Blob(byte[] bytes)
        {
            var lf = new List<byte>(bytes.Length);
            for (int i = 0; i < bytes.Length; i++)
                if (bytes[i] != '\r' || i + 1 >= bytes.Length || bytes[i + 1] != '\n') lf.Add(bytes[i]);
            var head = System.Text.Encoding.ASCII.GetBytes("blob " + lf.Count + "\0");
            return Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(head.Concat(lf).ToArray())).ToLowerInvariant();
        }

        private void Fill(DiffItem item, Meta meta)
        {
            item.Units = meta.Units;
            item.Desc = meta.Description;
            item.Author = meta.Author;
            item.MadeBy = meta.MadeBy;
            item.States = item.Kind == "AI" ? meta.States : null;
            item.Sub = meta.Id;
            item.Picture = meta.Units.Select(_owner._units.Picture).FirstOrDefault(p => p != null);
            item.Family = Family(item.Rel, item.Kind, meta);
            var game = meta.Units.Select(_owner._units.Name).FirstOrDefault(n => n.Length > 0) ?? "";
            item.Name = item.Kind switch
            {
                "AI" or "formation" => game.Length > 0 ? game : Pretty(meta.Id),
                "map" or "room" => meta.Title.Length > 0 ? meta.Title : Pretty(meta.Id),
                "text" => meta.Title.Length > 0 ? meta.Title : meta.Id,
                "settings file" or "dungeon settings" => Path.GetFileName(item.Rel),
                _ => Pretty(meta.Id),
            };
        }

        // Two rows with one name (two AIs of a unit) are told apart by their file names.
        public void NameRows(IEnumerable<DiffItem> rows)
        {
            var list = rows.ToList();
            var shared = list.GroupBy(r => r.Name, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var row in list)
                if (!shared.Contains(row.Name)) row.Sub = "";
        }

        private DiffTwin Twin(string testRel, Meta testMeta, string projectRel)
        {
            var projectMeta = Read(projectRel, ReadFile(Project(projectRel)));
            DiffTwinFile File_(string file, Meta meta) => new()
            {
                Id = meta.Id,
                MadeBy = meta.MadeBy,
                When = File.Exists(file) ? File.GetLastWriteTime(file) : null,
            };
            var twin = new DiffTwin { Test = File_(Test(testRel), testMeta), Project = File_(Project(projectRel), projectMeta) };
            twin.Newer = twin.Test.When > twin.Project.When ? "test" : "project";
            return twin;
        }

        private static List<string?[]> Rows(List<(string Key, string? Before, string? After)> rows) =>
            rows.Select(r => new[] { r.Key, Clip(r.Before), Clip(r.After) }).ToList();
    }

    internal static string? Clip(string? value) => value == null ? null : value.Length > 90 ? value[..87] + "..." : value;
}
