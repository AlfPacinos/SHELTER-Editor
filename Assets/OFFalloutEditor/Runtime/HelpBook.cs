using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace OFFalloutEditor
{
    /// <summary>The in-tool "how to use" manual: chapters of pages read from Help/HowToUse.md.</summary>
    public sealed class HelpBook
    {
        public sealed class Page
        {
            public string Id = "", Title = "", Chapter = "";
            public readonly List<string> Lines = new List<string>();
            public string Text { get { return Title + "\n" + string.Join("\n", Lines); } }
        }

        public sealed class Chapter
        {
            public string Title = "";
            public readonly List<Page> Pages = new List<Page>();
        }

        public readonly List<Chapter> Chapters = new List<Chapter>();
        public IEnumerable<Page> Pages { get { return Chapters.SelectMany(c => c.Pages); } }

        public static string DefaultPath { get { return Path.Combine(UnityEngine.Application.dataPath, "OFFalloutEditor", "Help", "HowToUse.md"); } }

        public static HelpBook Load(string path)
        {
            return Parse(File.Exists(path) ? File.ReadAllText(path) : "# Help\n## Help not found {intro}\nThe help file is missing: " + path);
        }

        /// <summary>"# Chapter", "## Page title {id}", then the page's lines.</summary>
        public static HelpBook Parse(string text)
        {
            var book = new HelpBook();
            Chapter chapter = null;
            Page page = null;
            foreach (string raw in text.Replace("\r", "").Split('\n'))
            {
                if (raw.StartsWith("## "))
                {
                    if (chapter == null) book.Chapters.Add(chapter = new Chapter { Title = "Help" });
                    Match m = Regex.Match(raw.Substring(3), @"^(.*?)\s*\{(\w+)\}\s*$");
                    page = new Page { Title = m.Success ? m.Groups[1].Value.Trim() : raw.Substring(3).Trim(), Chapter = chapter.Title };
                    page.Id = m.Success ? m.Groups[2].Value : page.Title.ToLowerInvariant();
                    chapter.Pages.Add(page);
                }
                else if (raw.StartsWith("# ")) { book.Chapters.Add(chapter = new Chapter { Title = raw.Substring(2).Trim() }); page = null; }
                else if (page != null) page.Lines.Add(raw);
            }
            foreach (Page p in book.Pages)
                while (p.Lines.Count > 0 && p.Lines[p.Lines.Count - 1].Trim().Length == 0) p.Lines.RemoveAt(p.Lines.Count - 1);
            return book;
        }

        public Page Find(string id)
        {
            return Pages.FirstOrDefault(p => p.Id == id);
        }

        /// <summary>Pages that hold every word of the search, best (title) matches first.</summary>
        public List<Page> Search(string query)
        {
            string[] words = (query ?? "").ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) return Pages.ToList();
            return Pages.Where(p => words.All(w => p.Text.ToLowerInvariant().Contains(w)))
                .OrderByDescending(p => words.Count(w => p.Title.ToLowerInvariant().Contains(w))).ToList();
        }

        /// <summary>Turns **bold** and `code` into Unity rich text.</summary>
        public static string Rich(string line)
        {
            string s = line.Replace("<", "&lt;").Replace(">", "&gt;");
            s = Regex.Replace(s, @"\*\*(.+?)\*\*", "<b>$1</b>");
            s = Regex.Replace(s, "`(.+?)`", "<color=#E8B04B>$1</color>");
            return s.Replace("&lt;", "<\u200B").Replace("&gt;", "\u200B>");
        }
    }
}
