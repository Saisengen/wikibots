using MySql.Data.MySqlClient;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Xml;
class pair { public string page, file; public logrecord deletion_data; }
class logrecord { public string deleter, comment; }
public class Root { public bool batchcomplete; public Limits limits; public Query query; public Continue @continue; }
public class Query { public List<Page> pages; public List<Allpage> allpages; }
public class Allpage { public int pageid; public int ns; public string title; }
public class Image { public int ns; public string title; }
public class Limits { public int allpages, images, revisions; }
public class Page { public int pageid, ns; public string title; public List<Image> images; public List<Revision> revisions; }
public class Revision { public DateTime timestamp; }
public class Continue { public string apcontinue; public string @continue; }
class Program
{
    static DateTime now; static string[] genitive_month = new string[13] { "", "января", "февраля", "марта", "апреля", "мая", "июня", "июля", "августа", "сентября", "октября", "ноября", "декабря" }, creds;
    static HttpClient site;
    static string e(string input) { return Uri.EscapeDataString(input); } static int i(Object input) { return Convert.ToInt32(input); }
    static string readpage(string input) { return site.GetStringAsync("https://ru.wikipedia.org/wiki/" + e(input) + "?action=raw").Result; }
    static bool page_exists(string domain, string pagename) { return !site.GetStringAsync("https://" + domain + ".org/w/api.php?action=query&format=xml&prop=info&titles=" + e(pagename)).Result.Contains("page _idx=\"-1\""); }
    static string escape_comment(string comment)
    {
        if (comment == null)
            return "";
        else {
            string result = comment.Replace("[[", "[[:");
            if (result.Contains("{") || result.Contains("}") || result.Contains("|"))
                result = "<nowiki>" + result + "</nowiki>";
            return result;
        }
    }
    static HttpClient login(string lang, string login, string password, string ua)
    {
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = true, UseCookies = true, CookieContainer = new CookieContainer() }); client.DefaultRequestHeaders.Add("User-Agent", ua);
        var result = client.GetAsync("https://" + lang + ".wikipedia.org/w/api.php?action=query&meta=tokens&type=login&format=xml").Result; var doc = new XmlDocument(); doc.LoadXml(result.Content
            .ReadAsStringAsync().Result); var logintoken = doc.SelectSingleNode("//tokens/@logintoken").Value; var result1 = client.PostAsync("https://" + lang + ".wikipedia.org/w/api.php", new
                FormUrlEncodedContent(new Dictionary<string, string> { { "action", "login" }, { "lgname", login }, { "lgpassword", password }, { "lgtoken", logintoken }, { "format", "xml" } })).Result.Content.ReadAsStringAsync().Result; return client;
    }
    static void save(string lang, string title, string text, string comment) {
        var doc = new XmlDocument(); var result = site.GetAsync("https://" + lang + ".wikipedia.org/w/api.php?action=query&format=xml&meta=tokens&type=csrf").Result; if (!result.IsSuccessStatusCode) return;
        doc.LoadXml(result.Content.ReadAsStringAsync().Result); var token = doc.SelectSingleNode("//tokens/@csrftoken").Value; var result1 = site.PostAsync("https://" + lang + ".wikipedia.org/w/api.php",
            new MultipartFormDataContent { { new StringContent("edit"), "action" }, { new StringContent(title), "title" }, { new StringContent(text), "text" }, { new StringContent("xml"), "format" },
                { new StringContent(comment), "summary" }, { new StringContent(token), "token" }/*, { new StringContent("1"), "bot" }*/ }).Result.Content.ReadAsStringAsync().Result;
    }
    static void rsave(string title, string text) { save("ru", title, text, ""); }
    static void astro_update()
    {
        string github_base_url = "https://raw.githubusercontent.com/Saisengen/wikibots/refs/heads/main/astro-updater/";
        var requests = new Dictionary<string, string> { { "stars-by-cluster", "Википедия:Автоматически формируемые списки звёзд по скоплениям" }, { "exoplanets-by-constellation", "Википедия:Автоматически " +
                "формируемые списки экзопланет по созвездиям" }, { "exoplanetary-systems", "Википедия:Автоматически формируемые шаблоны экзопланетных систем" }, { "astrocatalogs", "Википедия:Автоматически " +
                "формируемые шаблоны по астрокаталогам" }, { "stars-by-constellation", "Навигационные шаблоны:Звёзды по созвездиям" } };
        foreach (var rq in requests.Keys)
        {
            var query = new StreamReader(site.GetStreamAsync(github_base_url + rq + ".rq").Result).ReadToEnd().Replace("{", "{{").Replace("}", "}}").Replace("{{0}}", "{0}"); var pages = new List<string>();
            var r = new XmlTextReader(new StringReader(site.GetStringAsync("https://ru.wikipedia.org/w/api.php?action=query&format=xml&list=categorymembers&cmprop=title&cmlimit=max&cmtitle=К:" + requests[rq]).Result));
            while (r.Read())
                if (r.Name == "cm")
                    pages.Add(r.GetAttribute("title"));
            foreach (var title in pages) {
                var r2 = new XmlTextReader(new StringReader(site.GetStringAsync("https://ru.wikipedia.org/w/api.php?action=query&prop=pageprops&ppprop=wikibase_item&format=xml&titles=" + title).Result));
                while (r2.Read())
                    if (r2.Name == "pageprops") {
                        var result = site.PostAsync("https://query.wikidata.org/sparql", new FormUrlEncodedContent(new Dictionary<string, string> { { "query", string.Format(query,
                            r2.GetAttribute("wikibase_item")) } })).Result;
                        var newtext = result.Content.ReadAsStringAsync().Result.Replace("\r", "").Replace("line\n", "").Replace("\"", "");
                        if (!newtext.StartsWith("<") && newtext.Length > 0 && (title.StartsWith("Список") && newtext.StartsWith("'''{{subst") || title.StartsWith("Шаблон:") && title != "Шаблон:Звёзды по созвездиям")) {
                            var oldtext = readpage(title); if (!newtext.StartsWith("upstream") && !newtext.StartsWith("SPARQL") && Math.Abs(oldtext.Length - newtext.Length) > 2) {
                                if (oldtext.Length - newtext.Length < 2048)
                                    rsave(title, newtext);
                                else { var w = new StreamWriter(title + ".txt"); w.Write(newtext); w.Close(); }
                            }
                        }
                    }
            }
        }
    }
    static void deleted_and_moved_cats_containing_pages()
    {
        string result = "{{Плавающая шапка таблицы}}<center>См. также [[/За всё время]].\n{|class=\"standard sortable ts-stickytableheader\"\n!Таймстамп!!Откуда (страниц в категории)!!Куда (страниц в категории)!!Юзер!!Коммент";
        var r = new XmlTextReader(new StringReader(site.GetStringAsync("https://ru.wikipedia.org/w/api.php?action=query&list=logevents&format=xml&leprop=title|user|timestamp|comment|details&letype=move&lenamespace=14&lelimit=max").Result));
        while (r.Read())
            if (r.NodeType == XmlNodeType.Element && r.Name == "item" && r.GetAttribute("title") != null) {
                string oldtitle = r.GetAttribute("title");
                var rr = new XmlTextReader(new StringReader(site.GetStringAsync("https://ru.wikipedia.org/w/api.php?action=query&format=xml&prop=categoryinfo&titles=" + e(oldtitle)).Result));
                while (rr.Read())
                    if (rr.NodeType == XmlNodeType.Element && rr.Name == "page" && rr.GetAttribute("missing") != null) {
                        rr.Read();
                        if (rr.Name == "categoryinfo" && rr.GetAttribute("size") != "0") {
                            string user = r.GetAttribute("user"); string timestamp = r.GetAttribute("timestamp").Substring(0, 10); string comment = escape_comment(r.GetAttribute("comment"));
                            r.Read(); string newtitle = r.GetAttribute("target_title");
                            result += "\n|-\n|" + timestamp + "||[[:" + oldtitle + "]] ({{PAGESINCATEGORY:" + oldtitle.Substring(10) + "}})||[[:" + newtitle + "]] ({{PAGESINCATEGORY:" +
                                newtitle.Substring(10) + "}})||[[u:" + user + "]]||" + comment;
                        }
                    }
            }
        rsave("u:MBH/Переименованные категории с недоперенесёнными страницами", result + "\n|}");

        result = "{{Плавающая шапка таблицы}}<center>См. также [[/За всё время]].\n{|class=\"standard sortable ts-stickytableheader\"\n!Таймстамп!!Имя (страниц в категории)!!Юзер!!Коммент";
        r = new XmlTextReader(new StringReader(site.GetStringAsync("https://ru.wikipedia.org/w/api.php?action=query&list=logevents&format=xml&leprop=title|user|timestamp|comment|details&leaction=delete/delete&lenamespace=14&lelimit=max").Result));
        while (r.Read())
            if (r.NodeType == XmlNodeType.Element && r.Name == "item" && r.GetAttribute("title") != null) {
                string title = r.GetAttribute("title");
                var rr = new XmlTextReader(new StringReader(site.GetStringAsync("https://ru.wikipedia.org/w/api.php?action=query&format=xml&prop=categoryinfo&titles=" + e(title)).Result));
                while (rr.Read())
                    if (rr.NodeType == XmlNodeType.Element && rr.Name == "page" && rr.GetAttribute("missing") != null) {
                        rr.Read();
                        if (rr.Name == "categoryinfo" && rr.GetAttribute("size") != "0") {
                            string user = r.GetAttribute("user"); string timestamp = r.GetAttribute("timestamp").Substring(0, 10); string comment = escape_comment(r.GetAttribute("comment"));
                            result += "\n|-\n|" + timestamp + "||[[:" + title + "]] ({{PAGESINCATEGORY:" + title.Substring(10) + "}})||[[u:" + user + "]]||" + comment;
                        }
                    }
            }
        rsave("u:MBH/Удалённые категории со страницами", result += "\n|}");
    }
    static void cheka_update()
    {
        string cheka_current_text = readpage("ВП:Коллективные итоги на КУ"); var header_rgx = new Regex(@"== *\[\[:?([^=]*)\]\] *=="); int number_of_nominations = header_rgx.Matches(cheka_current_text).Count;
        string excluded_pages = ""; string new_nominated = ""; string exclude_regex = readpage("ВП:Коллективные итоги на КУ/Пропускать");
        var afd_template = new Regex(@"\{\{ *(КУ|К удалению|afdd?) *\| *([^}|]+) *[|}]", RegexOptions.IgnoreCase); var articles_for_skip = new Regex(exclude_regex.Trim()); int limit = 60;
        if (number_of_nominations <= limit - 5) {
            var nominated_before = new List<string>();
            foreach (Match h in header_rgx.Matches(cheka_current_text))
                nominated_before.Add(h.Groups[1].Value);
            foreach (Match h in header_rgx.Matches(readpage("ВП:Коллективные итоги на КУ/Нужен один голос")))
                nominated_before.Add(h.Groups[1].Value);
            foreach (Match h in header_rgx.Matches(readpage("ВП:Коллективные итоги на КУ/Зависшее")))
                nominated_before.Add(h.Groups[1].Value);
            for (int months = 65; months > 0; months--) {
                using (var r = new XmlTextReader(new StringReader(site.GetStringAsync("https://ru.wikipedia.org/w/api.php?action=query&list=categorymembers" +
            "&format=xml&cmtitle=К:Википедия:Месяцев просрочки на КУ:" + months + "&cmprop=title&cmlimit=max").Result)))
                    while (r.Read())
                        if (r.Name == "cm") {
                            string nominated_page = r.GetAttribute("title");
                            if (!nominated_before.Contains(nominated_page))
                                if (articles_for_skip.IsMatch(nominated_page))
                                    excluded_pages += "* [[" + nominated_page + "]]\n";
                                else {
                                    string pagetext = readpage(nominated_page);
                                    string date = afd_template.Match(pagetext).Groups[2].Value;
                                    var human_date = iso_to_ru_date(date);
                                    if (human_date != "error") {
                                        string link_to_discussion = "ВП:К удалению/" + human_date + "#" + nominated_page; number_of_nominations++; new_nominated += "[[" + nominated_page + "]], ";
                                        cheka_current_text += "\n==[[:" + nominated_page + "]]==\nНа КУ с [[" + link_to_discussion + "|" + human_date + "]]. Голосование с " + now.Day + " " + genitive_month
                                            [now.Month] + " " + now.Year + ".\n{{КИКУ-голоса\n|ост1=\n|ост2=\n|ост3=\n|ост4=\n|ост5=\n|ост6=\n|удал1=\n|удал2=\n|удал3=\n|удал4=\n|удал5=\n|удал6=\n|обс=\n}}\n";
                                        try {
                                            var KUpage_text = readpage("ВП:К удалению/" + human_date); var rgx = new Regex(@"== *\[\[:?" + nominated_page + @"\]\] *==+");
                                            if (rgx.IsMatch(KUpage_text)) {
                                                KUpage_text = rgx.Replace(KUpage_text, "$&\n<small>Вынесено на [[ВП:КИКУ#" + nominated_page + "|голосование админов и ПИ]] из-за просроченности номинации. ~~~~</small>\n");
                                                save("ru", "ВП:К удалению/" + human_date, KUpage_text, "[[" + nominated_page + "]] вынесена на [[ВП:КИКУ]]");
                                            }
                                        } catch { }
                                        if (number_of_nominations >= limit)
                                            goto end;
                                    }
                                }
                        }
            }
        end: save("ru", "ВП:Коллективные итоги на КУ", cheka_current_text, new_nominated);
            rsave("ВП:Коллективные итоги на КУ/Пропущенное", excluded_pages);
        }
    }
    static string iso_to_ru_date(string date)
    {
        var rudate = new Regex(@"\d\d? \w+ \d{4}");
        if (rudate.IsMatch(date))
            return date;
        else try {
            var parts = date.Split('-'); string year = parts[0]; string day = parts[2].Length == 2 && parts[2][0] == '0' ? parts[2].Substring(1) : parts[2]; string month = genitive_month[i(parts[1])];
            return day + " " + month + " " + year;
        }
        catch { return "error"; }
    }
    static string file_exclusion_query;
    static void exclude_deleted_files()
    {
        file_exclusion_query = "https://{domain}.org/w/api.php?action=query&format=xml&list=logevents&leprop=title|user|comment&leaction=delete/delete&lenamespace=6&lelimit=max&leend=" + now.AddDays(-1)
            .ToString("yyyy-MM-ddTHH:mm:ss"); deleted_files_ru(); deleted_files_commons();
    }
    static void delete_transclusion(pair dp, bool isCommons)
    {
        string initial_text = site.GetStringAsync("https://ru.wikipedia.org/wiki/" + e(dp.page) + "?action=raw").Result; string new_page_text = initial_text;
        string filename = dp.file[4] == ':' ? dp.file.Substring(5) : dp.file; string rgxtext = Regex.Escape(filename).Replace(" ", "[ _]+"); rgxtext = "(" + rgxtext + "|" + e(filename) + ")";
        var r1 = new Regex(@" *\[\[\s*(file|image|файл|изображение):\s*" + rgxtext + @"[^[\]]*\]\]", RegexOptions.IgnoreCase);
        var r2 = new Regex(@" *\[\[\s*(file|image|файл|изображение):\s*" + rgxtext + @"[^[]*(\[\[[^\[\]]*\]\][^[\]]*)*\]\]", RegexOptions.IgnoreCase);
        var r3 = new Regex(@" *<\s*gallery[^>]*>\s*(file|image|файл|изображение):\s*" + rgxtext + @"[^\n]*<\s*/gallery\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        var r4 = new Regex(@" *(<\s*gallery[^>]*>.*)(file|image|файл|изображение):\s*" + rgxtext + @"[^\n]*", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        var r5 = new Regex(@" *(<\s*gallery[^>]*>.*)" + rgxtext + @"[^\n]*", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        var r6 = new Regex(@" *<\s*gallery[^>]*>\s*<\s*/gallery\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        var r7 = new Regex(@" *\{\{\s*(flagicon image|audio)[^|}]*\|\s*" + rgxtext + @"[^}]*\}\}");
        var r8 = new Regex(@" *([=|]\s*)(file|image|файл|изображение):\s*" + rgxtext, RegexOptions.IgnoreCase);
        var r9 = new Regex(@" *([=|]\s*)" + rgxtext, RegexOptions.IgnoreCase); new_page_text = r1.Replace(new_page_text, "");
        new_page_text = r2.Replace(new_page_text, ""); new_page_text = r3.Replace(new_page_text, ""); new_page_text = r4.Replace(new_page_text, "$1"); new_page_text = r5.Replace(new_page_text, "$1");
        new_page_text = r6.Replace(new_page_text, ""); new_page_text = r7.Replace(new_page_text, ""); new_page_text = r8.Replace(new_page_text, "$1"); new_page_text = r9.Replace(new_page_text, "$1");
        if (new_page_text != initial_text)
            try {
                string comment = "[[file:" + filename + "]] удалён [[user:" + dp.deletion_data.deleter + "]] по причине " + dp.deletion_data.comment;
                save("ru", dp.page, new_page_text, isCommons ? comment.Replace("[[", "[[c:") : comment);
                if (dp.page.StartsWith("Шаблон:")) {
                    string logpage_text = site.GetStringAsync("https://ru.wikipedia.org/wiki/u:MBH/Шаблоны с удалёнными файлами?action=raw").Result;
                    rsave("u:MBH/Шаблоны с удалёнными файлами", logpage_text + "\n* [[" + dp.page + "]]");
                }
            } catch (Exception e) { Console.WriteLine(e.ToString()); }
    }
    static void find_and_delete_usages(Dictionary<string, logrecord> deletedfiles, bool iscommons)
    {
        foreach (var df in deletedfiles.Keys.ToList()) {
            if (page_exists("ru.wikipedia", df))
                deletedfiles.Remove(df);
            using (var r = new XmlTextReader(new StringReader(site.GetStringAsync("https://ru.wikipedia.org/w/api.php?action=query&format=xml&prop=fileusage&fuprop=title&fulimit=max&titles=" +
                e(df)).Result))) {
                bool file_is_used = true; string ru_filename = ""; while (r.Read()) {
                    if (r.NodeType == XmlNodeType.Element && r.Name == "page") { ru_filename = r.GetAttribute("title"); file_is_used = r.GetAttribute("_idx")[0] != '-'; }
                    if (r.Name == "fu" && !file_is_used) {
                        int ns = i(r.GetAttribute("ns"));
                        if (ns % 2 == 0 && ns != 4 && ns != 104 && ns != 106)
                            try { delete_transclusion(new pair { file = ru_filename, deletion_data = deletedfiles[ru_filename.Replace("Файл:", "File:")], page = r.GetAttribute("title") }, iscommons); }
                            catch { try { delete_transclusion(new pair { file = ru_filename, deletion_data = deletedfiles[ru_filename], page = r.GetAttribute("title") }, iscommons); } catch { } }
                    }
                }
            }
        }
    }
    static void deleted_files_commons()
    {
        var deletedfiles = new Dictionary<string, logrecord>(); string cont = "", query = file_exclusion_query.Replace("{domain}", "commons.wikimedia");
        var invalid_reasons_for_deletion = new Regex("temporary|maintenance|old revision|redirect", RegexOptions.IgnoreCase);
        while (cont != null)
            using (var r = new XmlTextReader(new StringReader(cont == "" ? site.GetStringAsync(query).Result : site.GetStringAsync(query + "&lecontinue=" + cont).Result))) {
                r.Read(); r.Read(); r.Read(); cont = r.GetAttribute("lecontinue"); while (r.Read())
                    if (r.Name == "item") {
                        string title = r.GetAttribute("title");
                        if (title == null) continue;
                        string comment = r.GetAttribute("comment") ?? "";
                        if (!deletedfiles.ContainsKey(title) && !invalid_reasons_for_deletion.IsMatch(comment))
                            deletedfiles.Add(title, new logrecord { deleter = r.GetAttribute("user"), comment = comment });
                    }
            }
        find_and_delete_usages(deletedfiles, true);
    }
    static void deleted_files_ru()
    {
        var deletedfiles = new Dictionary<string, logrecord>(); var replacedfiles = new Dictionary<string, logrecord>(); var usages_for_deletion = new HashSet<pair>(); var replacingpairs = new HashSet<pair>();
        string cont = "", query = file_exclusion_query.Replace("{domain}", "ru.wikipedia"); var commons_importer_link = new Regex(@"commons.wikimedia.org/wiki/File:([^ ])", RegexOptions.IgnoreCase);
        var file_is_replaced_rgx = new Regex("КБУ#Ф[178]|икисклад|ommons", RegexOptions.IgnoreCase); var inner_link_to_replacement_file = new Regex(@"\[\[(:?c:|:?commons:|)(File|Файл):([^\]]*)\]\]", RegexOptions.IgnoreCase);
        while (cont != null) {
            using (var r = new XmlTextReader(new StringReader(cont == "" ? site.GetStringAsync(query).Result : site.GetStringAsync(query + "&lecontinue=" + cont).Result))) {
                r.Read(); r.Read(); r.Read(); cont = r.GetAttribute("lecontinue"); while (r.Read())
                    if (r.Name == "item" && r.GetAttribute("title") != null) {
                        string comm = r.GetAttribute("comment") ?? ""; string filename = r.GetAttribute("title");
                        if (!page_exists("commons.wikimedia", "file:" + filename.Substring(5)))
                            if (file_is_replaced_rgx.IsMatch(comm) && ((inner_link_to_replacement_file.IsMatch(comm) && inner_link_to_replacement_file.Match(comm).Groups[3].Value != filename.Substring(5))
                                || (commons_importer_link.IsMatch(comm) && commons_importer_link.Match(comm).Groups[1].Value != filename.Substring(5))) && !replacedfiles.ContainsKey(filename))
                                replacedfiles.Add(filename, new logrecord { deleter = r.GetAttribute("user"), comment = comm });
                            else if (!deletedfiles.ContainsKey(filename))
                                deletedfiles.Add(filename, new logrecord { deleter = r.GetAttribute("user"), comment = comm });
                    }
            }
        }
        foreach (var rf in replacedfiles.Keys.ToList())
            using (var r = new XmlTextReader(new StringReader(site.GetStringAsync("https://ru.wikipedia.org/w/api.php?action=query&format=xml&prop=fileusage&fuprop=title&fulimit=max&titles=" +
                e(rf)).Result))) {
                bool file_exists = true; string filename = "";
                while (r.Read()) {
                    if (r.NodeType == XmlNodeType.Element && r.Name == "page") { filename = r.GetAttribute("title").Substring(5); file_exists = r.GetAttribute("_idx")[0] != '-'; }
                    if (r.Name == "fu" && !file_exists && i(r.GetAttribute("ns")) % 2 == 0) {
                        var page = r.GetAttribute("title"); string initial_text = site.GetStringAsync("https://ru.wikipedia.org/wiki/" + e(page) + "?action=raw").Result; string newname;
                        try { newname = inner_link_to_replacement_file.Match(replacedfiles[rf].comment).Groups[3].Value; } catch { newname = commons_importer_link.Match(replacedfiles[rf].comment).Groups[1].Value; }
                        string rgxtext = filename.Replace(" ", "[ _]"); rgxtext = "(" + rgxtext + "|" + e(filename) + ")"; var rgx = new Regex(rgxtext, RegexOptions.IgnoreCase);
                        string new_page_text = rgx.Replace(initial_text, newname);
                        if (new_page_text != initial_text)
                            try { save("ru", page, new_page_text, "[[" + rf + "]] удалён [[u:" + replacedfiles[rf].deleter + "]] по причине " + replacedfiles[rf].comment); }
                            catch (Exception e) { Console.WriteLine(e.ToString()); }
                    }
                }
            }
        find_and_delete_usages(deletedfiles, false);
    }
    public class flagsRoot { public Dictionary<string, HashSet<string>> userSet; public List<string> users_talkLinkOnly; }
    static flagsRoot bigResult = new flagsRoot() {
        users_talkLinkOnly = new List<string>(), userSet = new Dictionary<string, HashSet<string>>() { { "A", new HashSet<string>() }, { "Ar", new HashSet<string>() }, { "B", new HashSet<string>() }, { "C", new 
                HashSet<string>() }, { "D", new HashSet<string>() }, { "E", new HashSet<string>() },{ "F", new HashSet<string>() }, { "I", new HashSet<string>() }, { "I+", new HashSet<string>() }, { "O", new 
                HashSet<string>() }, { "S", new HashSet<string>() },{ "T", new HashSet<string>() }, { "V", new HashSet<string>() }, { "bots", new HashSet<string>() } }
    };
    static void flag_lists()
    {
        var other_flags = readpage("ВП:Гаджеты/Флаги участников/Нетехнические флаги").Split('\n');
        foreach (var user in other_flags[0].Substring(other_flags[0].IndexOf(':') + 1).Split('|')) bigResult.userSet["Ar"].Add(user);
        foreach (var user in other_flags[1].Substring(other_flags[1].IndexOf(':') + 1).Split('|')) bigResult.userSet["D"].Add(user);
        foreach (var user in other_flags[2].Substring(other_flags[2].IndexOf(':') + 1).Split('|')) bigResult.userSet["I+"].Add(user);
        foreach (var user in other_flags[3].Substring(other_flags[3].IndexOf(':') + 1).Split('|')) bigResult.users_talkLinkOnly.Add(user);
        var pats = new HashSet<string>(); var rolls = new HashSet<string>(); var apats = new HashSet<string>(); var fmovers = new HashSet<string>();
        get_flag_owners("editor", pats, false); get_flag_owners("rollbacker", rolls, false); get_flag_owners("autoreview", apats, false); get_flag_owners("filemover", fmovers, false);
        get_flag_owners("bureaucrat", bigResult.userSet["B"], false); get_flag_owners("sysop", bigResult.userSet["A"], false); get_flag_owners("interface-admin", bigResult.userSet["F"], false);
        get_flag_owners("global-rollbacker", rolls, true); get_flag_owners("engineer", bigResult.userSet["E"], false); get_flag_owners("checkuser", bigResult.userSet["C"], false);
        get_flag_owners("suppress", bigResult.userSet["O"], false); get_flag_owners("steward", bigResult.userSet["S"], true); get_flag_owners("closer", bigResult.userSet["I"], false);
        get_flag_owners("bot", bigResult.userSet["bots"], false); get_flag_owners("vrt-permissions", bigResult.userSet["T"], true);
        foreach (var str in readpage("u:EyeBot/Список одобренных участников").Split('\n'))
            if (str.StartsWith("Участни")) {
                string user = str.Substring(str.IndexOf(':') + 1);
                if (!bigResult.userSet["A"].Contains(user))
                    bigResult.userSet["V"].Add(user);
            }
        var patnotrolls = new HashSet<string>(pats); patnotrolls.ExceptWith(rolls); var rollnotpats = new HashSet<string>(rolls); rollnotpats.ExceptWith(pats);
        var patrolls = new HashSet<string>(pats); patrolls.IntersectWith(rolls);
        string little_result = "{\"userSet\":{\"p,r\":" + serialize(patrolls, true) + ",\"ap\":" + serialize(apats, true) + ",\"p\":" + serialize(patnotrolls, true) + ",\"r\":" + serialize(rollnotpats,
            true) + "," + "\"f\":" + serialize(fmovers, true) + "}}";
        foreach (var list in bigResult.userSet)
            if (list.Key != "bots")
                list.Value.ExceptWith(bigResult.userSet["bots"]);
        bigResult.userSet.Remove("bots");
        rsave("MediaWiki:Gadget-markothers.json", little_result);
        rsave("MediaWiki:Gadget-markadmins.json", JsonConvert.SerializeObject(bigResult));
    }
    static string serialize(HashSet<string> list, bool little_flag)
    {
        list.ExceptWith(bigResult.userSet["bots"]);
        if (little_flag) {
            list.ExceptWith(bigResult.userSet["A"]); list.ExceptWith(bigResult.userSet["I"]); list.ExceptWith(bigResult.userSet["E"]); list.ExceptWith(bigResult.userSet["I+"]); list.ExceptWith(bigResult.userSet["B"]);
        }
        return JsonConvert.SerializeObject(list);
    }
    static void get_flag_owners(string flag, HashSet<string> list, bool global)
    {
        MySqlConnection connect; MySqlCommand command;
        if (global) {
            connect = new MySqlConnection(creds[2].Replace("%project%", "centralauth")); command = new MySqlCommand(
                "SELECT cast(gu_name as char) user FROM global_user_groups JOIN globaluser ON gu_id=gug_user WHERE gug_group='" + flag + "';", connect);
        }
        else {
            connect = new MySqlConnection(creds[2].Replace("%project%", "ruwiki")); command = new MySqlCommand(
                "select cast(user_name as char) user from user_groups join user on user_id = ug_user where ug_group = '" + flag + "'", connect);
        }
        connect.Open(); var rdr = command.ExecuteReader();
        while (rdr.Read()) {
            string user = rdr.GetString(0);
            if (flag == "sysop") {
                if (!bigResult.userSet["B"].Contains(user))
                    list.Add(user);
            }
            else if (flag == "closer") {
                if (!bigResult.userSet["I+"].Contains(user) && !bigResult.userSet["D"].Contains(user))
                    list.Add(user);
            }
            else if (!list.Contains(user) && (!global || has_edits_in_ruwiki(user)))
                list.Add(user);
        }
        rdr.Close();
    }
    static bool has_edits_in_ruwiki(string user)
    {
        var rgx = new Regex(@"count=""(\d+)""");
        try {
            if (i(rgx.Match(site.GetStringAsync("https://ru.wikipedia.org/w/api.php?action=query&format=xml&list=users&usprop=editcount&ususers=" + e(user)).Result).Groups[1].Value) > 95)
                return true;
        }  catch { }
        return false;
    }
    static void main_inc_bot()
    {
        var except_rgx = new Regex(@"#(REDIRECT|перенаправление) \[\[|\{\{ *db-|\{\{ *к удалению|инкубатор, (на доработке|черновик ВУС)", RegexOptions.Singleline | RegexOptions.IgnoreCase);
        var inc_tmplt_rgx = new Regex(@"\{\{[^{}|]*инкубатор[^{}]*\}\}\n", RegexOptions.IgnoreCase); var suppressed_cats_rgx = new Regex(@"\[\[ *: *(category|категория|к) *:", RegexOptions.IgnoreCase);
        var cats_rgx = new Regex(@"\[\[ *(Category|Категория|К) *:.*?\]\]", RegexOptions.Singleline | RegexOptions.IgnoreCase); int num_of_nominated_pages = 0; string afd_addition = "";
        var index_rgx = new Regex("__(INDEX|ИНДЕКС)__", RegexOptions.IgnoreCase); string afd_pagename = "Википедия:К удалению/" + now.Day + " " + genitive_month[now.Month] + " " + now.Year; var ts = now;
        var unpatbot = login("ru", creds[4], creds[5], creds[3]);
        var rdr = new XmlTextReader(new StringReader(site.GetStringAsync("https://ru.wikipedia.org/w/api.php?action=query&list=allpages&apnamespace=102&apfilterredir=nonredirects&aplimit=max&format=xml").Result));
        while (rdr.Read())
            if (rdr.Name == "p" && rdr.GetAttribute("title") != "Инкубатор:Песочница") {
                string incname = rdr.GetAttribute("title"); string pagetext = readpage(incname);
                if (!except_rgx.IsMatch(pagetext)) {
                    Root history = JsonConvert.DeserializeObject<Root>(site.GetStringAsync("https://ru.wikipedia.org/w/api.php?action=query&format=json&prop=revisions&formatversion=2&rvprop=timestamp" +
                    "&rvlimit=max&titles=" + e(incname)).Result);
                    if (now - history.query.pages[0].revisions.Last().timestamp > new TimeSpan(14, 0, 0, 0) && now - history.query.pages[0].revisions.First().timestamp > new TimeSpan(7, 0, 0, 0)) {
                        string newname = incname.Substring(10); string warning_text = "";
                        if (page_exists("ru.wikipedia", newname)) {
                            warning_text = " ВНИМАНИЕ: статья [[:" + newname + "]] уже существует."; newname += " (из Инкубатора)";
                        }
                        if (site.GetStringAsync("https://ru.wikipedia.org/w/api.php?action=query&format=xml&prop=info&inprop=protection&titles=" + e(newname)).Result.Contains("level=\"sysop\"")) {
                            warning_text = " ВНИМАНИЕ: статья [[:" + newname + "]] защищена от создания."; newname += " (из Инкубатора)";
                        }
                        string newtext = pagetext;
                        while (newtext.Contains("\n "))
                            newtext = newtext.Replace("\n ", "\n");
                        while (newtext.Contains("\n\n\n"))
                            newtext = newtext.Replace("\n\n\n", "\n\n");

                        save("ru", incname, "{{подст:КУ}}" + inc_tmplt_rgx.Replace(suppressed_cats_rgx.Replace(newtext, "[[К:"), ""), "удаление инк-шаблонов, возврат категорий, [[" + afd_pagename + "#" +
                            newname + "|вынос на КУ]]");
                        num_of_nominated_pages++;
                        afd_addition += "\n\n==[[" + newname + "]]==\n[[file:Songbird-egg.svg|20px]] Исчерпало срок нахождения в [[ВП:Инкубатор|]]е, нужно оценить допустимость нахождения статьи в основном " +
                            "пространстве." + warning_text + " [[u:MBHbot]] " + ts.ToString("HH:mm, d MMMM yyyy", new CultureInfo("ru-RU")) + " (UTC)"; ts = ts.AddMinutes(1);

                        var doc = new XmlDocument(); var result = unpatbot.GetAsync("https://ru.wikipedia.org/w/api.php?action=query&format=xml&meta=tokens&type=csrf").Result;
                        doc.LoadXml(result.Content.ReadAsStringAsync().Result); var unpat_token = doc.SelectSingleNode("//tokens/@csrftoken").Value; var request = new MultipartFormDataContent
                        { { new StringContent("move"), "action" }, { new StringContent(incname), "from" }, { new StringContent(newname), "to" }, { new StringContent("1"), "movetalk" },
                            { new StringContent("1"), "noredirect" }, { new StringContent(unpat_token), "token" } };
                        unpatbot.PostAsync("https://ru.wikipedia.org/w/api.php", request);
                    }
                    else {
                        if (!pagetext.Contains("{{В инкубаторе") && !pagetext.Contains("{{В Инкубаторе"))
                            pagetext = "{{В инкубаторе}}\n" + pagetext;
                        foreach (Match m in cats_rgx.Matches(pagetext))
                            pagetext = pagetext.Replace(m.ToString(), m.ToString().Replace("[[", "[[:"));
                        foreach (Match m in index_rgx.Matches(pagetext))
                            pagetext = pagetext.Replace(m.ToString(), "");
                        save("ru", incname, pagetext, "добавлен {{В инкубаторе}}, если не было, и [[Проект:Инкубатор/Подготовка статей|скрыты категории]], если были");
                    }
                }
            }
        if (num_of_nominated_pages > 0) {
            string afd_text = "";
            afd_text = page_exists("ru.wikipedia", afd_pagename) ? readpage(afd_pagename) : "{{КУ-Навигация}}\n\n";
            rsave(afd_pagename, afd_text + afd_addition);
        }
    }
    static void new_pages()
    {
        var infoboxrgx = new Regex(@"\n\s*\|.*"); var regexes = new Dictionary<string, Regex>(); var newpages = new Dictionary<string, string>(); var input = readpage("u:MBH/Новые статьи").Split('\n');
        for (int i = 0; i < input.Length / 2; i++) {
            regexes.Add(input[2 * i], new Regex(input[2 * i + 1], RegexOptions.IgnoreCase)); newpages.Add(input[2 * i], "");
        }
        var r = new XmlTextReader(new StringReader(site.GetStringAsync("https://ru.wikipedia.org/w/api.php?action=query&format=xml&list=logevents&leprop=title|user|timestamp&letype=create&lenamespace=0&lelimit=max").Result));
        while (r.Read())
            if (r.Name == "item") {
                string text;
                try { text = site.GetStringAsync("https://ru.wikipedia.org/wiki/" + e(r.GetAttribute("title")) + "?action=raw").Result; text = text.Substring(0, text.IndexOf("==")); text = infoboxrgx.Replace(text, ""); } catch { continue; }
                foreach (var x in regexes)
                    if (x.Value.IsMatch(text))
                        newpages[x.Key] += "*{{новая статья|" + r.GetAttribute("title") + "|" + r.GetAttribute("timestamp") + "|3=" + r.GetAttribute("user") + "}}\n";
            }
        foreach (var n in newpages)
            if (n.Value != "")
                rsave(n.Key, n.Value);
    }
    static void nonfree_files_in_nonmain_ns()
    {
        string apiout, cont = "", query = "https://ru.wikipedia.org/w/api.php?action=query&format=xml&prop=fileusage&generator=categorymembers&fuprop=title&fulimit=max&gcmtitle=К:Файлы:Несвободные&gcmtype=file&gcmlimit=1000";
        while (cont != null) {
            apiout = (cont == "" ? site.GetStringAsync(query).Result : site.GetStringAsync(query + "&gcmcontinue=" + e(cont)).Result);
            var r = new XmlTextReader(new StringReader(apiout)); r.Read(); r.Read(); r.Read(); cont = r.GetAttribute("gcmcontinue"); string file = "";
            while (r.Read()) {
                if (r.Name == "page")
                    file = r.GetAttribute("title");
                if (r.Name == "fu" && r.GetAttribute("ns") != "0" && r.GetAttribute("ns") != "102") {
                    string title = r.GetAttribute("title"); if (title == "Википедия:Форум/Авторское право/Файлы Инкубатора") continue;
                    string text = readpage(title); string initialtext = text; string filename = file.Substring(5);
                    filename = "(" + Regex.Escape(filename) + "|" + Regex.Escape(e(filename)) + ")"; filename = filename.Replace(@"\ ", "[ _]+");
                    var r1 = new Regex(@"\[\[\s*(file|image|файл|изображение):\s*" + filename + @"[^[\]]*\]\]", RegexOptions.IgnoreCase);
                    var r2 = new Regex(@"\[\[\s*(file|image|файл|изображение):\s*" + filename + @"[^[]*(\[\[[^\[\]]*\]\][^[\]]*)*\]\]", RegexOptions.IgnoreCase);
                    var r3 = new Regex(@"<\s*gallery[^>]*>\s*(file|image|файл|изображение):\s*" + filename + @"[^\n]*<\s*/gallery\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
                    var r4 = new Regex(@"(<\s*gallery[^>]*>.*)(file|image|файл|изображение):\s*" + filename + @"[^\n]*", RegexOptions.IgnoreCase | RegexOptions.Singleline);
                    var r5 = new Regex(@"(<\s*gallery[^>]*>.*)" + filename + @"[^\n]*", RegexOptions.IgnoreCase | RegexOptions.Singleline);
                    var r6 = new Regex(@"<\s*gallery[^>]*>\s*<\s*/gallery\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
                    var r7 = new Regex(@"\{\{\s*(flagicon image|audio)[^|}]*\|\s*" + filename + @"[^}]*\}\}");
                    var r8 = new Regex(@"([=|]\s*)(file|image|файл|изображение):\s*" + filename, RegexOptions.IgnoreCase);
                    var r9 = new Regex(@"([=|]\s*)" + filename, RegexOptions.IgnoreCase); text = r1.Replace(text, ""); text = r2.Replace(text, ""); text = r3.Replace(text, ""); text = r4.Replace(text, "$1");
                    text = r5.Replace(text, "$1"); text = r6.Replace(text, ""); text = r7.Replace(text, ""); text = r8.Replace(text, "$1"); text = r9.Replace(text, "$1");
                    if (text != initialtext) {
                        save("ru", title, text, "удаление несвободного файла из служебных пространств");
                        if (r.GetAttribute("ns") == "10") {
                            string tracktext = readpage("u:MBH/Шаблоны с удалёнными файлами"); rsave("u:MBH/Шаблоны с удалёнными файлами", tracktext + "\n* [[" + title + "]]");
                        }
                    }
                }
            }

        }
    }
    static void orphan_nonfree_files()
    {
        string cont, apiout, query, fucont = "", gcmcont = ""; var tagged_files = new HashSet<string>(); var nonfree_files = new HashSet<string>(); var unused_files = new HashSet<string>();
        query = "https://ru.wikipedia.org/w/api.php?action=query&format=xml&prop=fileusage&list=&continue=gcmcontinue||&generator=categorymembers&fulimit=max&gcmtitle=Категория:Файлы:Несвободные&gcmnamespace=6&gcmlimit=max";
        do {
            apiout = site.GetStringAsync(query + (fucont == "" ? "" : "&fucontinue=" + e(fucont)) + (gcmcont == "" ? "" : "&gcmcontinue=" + e(gcmcont))).Result;
            using (var r = new XmlTextReader(new StringReader(apiout))) {
                r.Read(); r.Read(); r.Read(); fucont = r.GetAttribute("fucontinue"); gcmcont = r.GetAttribute("gcmcontinue");
                if (fucont == null) fucont = ""; if (gcmcont == null) gcmcont = "";
                string filename = "";
                while (r.Read()) {
                    if (r.NodeType == XmlNodeType.Element && r.Name == "page")
                        filename = r.GetAttribute("title");
                    if (r.Name == "fu" && (r.GetAttribute("ns") == "0" || r.GetAttribute("ns") == "102") && !tagged_files.Contains(filename))
                        tagged_files.Add(filename);
                }
            }
        } while (fucont != "" || gcmcont != "");

        cont = ""; query = "https://ru.wikipedia.org/w/api.php?action=query&list=categorymembers&format=xml&cmtitle=Категория:Файлы:Несвободные&cmprop=title&cmnamespace=6&cmlimit=max";
        while (cont != null)
        {
            apiout = (cont == "" ? site.GetStringAsync(query).Result : site.GetStringAsync(query + "&cmcontinue=" + e(cont)).Result);
            using (var r = new XmlTextReader(new StringReader(apiout))) {
                r.Read(); r.Read(); r.Read(); cont = r.GetAttribute("cmcontinue");
                while (r.Read())
                    if (r.NodeType == XmlNodeType.Element && r.Name == "cm")
                        nonfree_files.Add(r.GetAttribute("title"));
            }
        }

        using (var r = new XmlTextReader(new StringReader(site.GetStringAsync("https://ru.wikipedia.org/w/api.php?action=query&list=embeddedin&format=xml&eititle=t:Orphaned-fairuse&einamespace=6&eilimit=max").Result)))
            while (r.Read())
                if (r.NodeType == XmlNodeType.Element && r.Name == "ei")
                    tagged_files.Add(r.GetAttribute("title"));

        nonfree_files.ExceptWith(tagged_files);
        var pagerx = new Regex(@"\|\s*статья\s*=\s*([^|\n]*)\s*\|");
        var redirrx = new Regex(@"#(redirect|перенаправление)\s*\[\[([^\]]*)\]\]", RegexOptions.IgnoreCase);
        foreach (var file in nonfree_files) {
            try {
                var legal_file_using_pages = new HashSet<string>();
                string file_descr = readpage(file);
                var x = pagerx.Matches(file_descr);
                foreach (Match xx in x)
                    legal_file_using_pages.Add(xx.Groups[1].Value);
                foreach (var page in legal_file_using_pages)
                    try {
                        string using_page_text = readpage(page);
                        if (!redirrx.IsMatch(using_page_text))
                            rsave(page, using_page_text + "\n");
                        else {
                            string redirect_target_page = redirrx.Match(using_page_text).Groups[1].Value;
                            string target_page_text = readpage(redirect_target_page);
                            rsave(redirect_target_page, target_page_text + "\n");
                        }
                    }
                    catch { continue; }
            }
            catch { }
        }
        foreach (var file in nonfree_files) {
            apiout = site.GetStringAsync("https://ru.wikipedia.org/w/api.php?action=query&format=xml&prop=fileusage&titles=" + e(file)).Result;
            if (!apiout.Contains("<fileusage>"))
                unused_files.Add(file);
        }

        foreach (var file in unused_files) {
            string uploaddate = "";
            string file_descr = readpage(file);
            using (var r = new XmlTextReader(new StringReader(site.GetStringAsync("https://ru.wikipedia.org/w/api.php?action=query&format=xml&prop=revisions&titles=" + e(file) + "&rvprop=timestamp&rvlimit=1&rvdir=newer").Result)))
                while (r.Read())
                    if (r.Name == "rev")
                        uploaddate = r.GetAttribute("timestamp").Substring(0, 10);
            if (now - DateTime.ParseExact(uploaddate, "yyyy-MM-dd", CultureInfo.InvariantCulture) > new TimeSpan(0, 1, 0, 0))
                save("ru", file, "{{subst:ofud}}\n" + file_descr, "вынос на КБУ неиспользуемого в статьях несвободного файла");
        }
    }
    static void outdated_templates()
    {
        var rgx = new Regex(@"\{\{\s*(Текущие события|Редактирую|Связь с текущим событием)[^{}]*\}\}", RegexOptions.IgnoreCase);
        foreach (string cat in new string[] { "Категория:Википедия:Статьи с просроченным шаблоном текущих событий", "Категория:Википедия:Просроченные статьи, редактируемые прямо сейчас" })
            using (var r = new XmlTextReader(new StringReader(site.GetStringAsync("https://ru.wikipedia.org/w/api.php?action=query&list=categorymembers&format=xml&cmtitle=" + cat + "&cmlimit=max").Result)))
                while (r.Read())
                    if (r.NodeType == XmlNodeType.Element && r.Name == "cm") {
                        string text = readpage(r.GetAttribute("title")); save("ru", r.GetAttribute("title"), rgx.Replace(text, ""), "удалены просроченные шаблоны");
                    }
    }
    static Regex redir_rgx = new Regex(@"#\w*\[\[ *([^#\]]*) *\]\]");
    static void redirs_deletion()
    {
        var doc = new XmlDocument(); var result = site.GetAsync("https://ru.wikipedia.org/w/api.php?action=query&format=xml&meta=tokens&type=csrf").Result; doc.LoadXml(result.Content.ReadAsStringAsync().Result);
        var token = doc.SelectSingleNode("//tokens/@csrftoken").Value; var legal_redirs = new List<string>();
        var r = new XmlTextReader(new StringReader(site.GetStringAsync("https://ru.wikipedia.org/w/api.php?action=query&format=xml&list=categorymembers&cmtitle=К:Википедия:Намеренные перенаправления между СО&cmlimit=max").Result));
        while (r.Read())
            if (r.Name == "cm")
                legal_redirs.Add(r.GetAttribute("pageid"));
        foreach (int ns in new int[] { 3, 1, 5, 7, 9, 11, 13, 15, 101, 103, 105, 107, 829 }) {
            string cont = "", query = "https://ru.wikipedia.org/w/api.php?action=query&format=xml&list=allredirects&arprop=title|ids&arnamespace=" + ns + "&arlimit=max";
            while (cont != null) {
                var r4 = new XmlTextReader(new StringReader(cont == "" ? site.GetStringAsync(query).Result : site.GetStringAsync(query + "&arcontinue=" + e(cont)).Result));
                r4.Read(); r4.Read(); cont = r4.GetAttribute("arcontinue"); while (r4.Read())
                    if (r4.Name == "r") {
                        string id = r4.GetAttribute("fromid");
                        if (!legal_redirs.Contains(id) && always_redir(id, false)) {
                            var r3 = new XmlTextReader(new StringReader(site.GetStringAsync("https://ru.wikipedia.org/w/api.php?action=query&format=xml&list=backlinks&blpageid=" + id).Result));
                            bool there_are_links = false;
                            while (r3.Read())
                                if (r3.Name == "bl" && !r3.GetAttribute("title").StartsWith("Википедия:Страницы с похожими названиями"))
                                    there_are_links = true;
                            if (!there_are_links)
                                result = site.PostAsync("https://ru.wikipedia.org/w/api.php", new MultipartFormDataContent { { new StringContent("delete"), "action" }, { new StringContent(id), "pageid" },
                                        { new StringContent(token), "token" }, { new StringContent("[[ВП:КБУ#П6|редирект на СО без ссылок]]"), "reason" } }).Result;
                        }
                    }
            }
        }
        var r2 = new XmlTextReader(new StringReader(site.GetStringAsync("https://ru.wikipedia.org/w/api.php?action=query&format=xml&list=querypage&qppage=BrokenRedirects&qplimit=max").Result));
        while (r2.Read())
            if (r2.Name == "page") {
                string redir_for_deletion = r2.GetAttribute("title");
                if (page_exists("ru.wikipedia", redir_for_deletion)) {
                    string target = redir_rgx.Match(readpage(redir_for_deletion)).Groups[1].Value;
                    if (always_redir(redir_for_deletion, true) && !page_exists("ru.wikipedia", target))
                        site.PostAsync("https://ru.wikipedia.org/w/api.php", new MultipartFormDataContent { { new StringContent("delete"), "action" }, { new StringContent(redir_for_deletion), "title" },
                            { new StringContent(token), "token" } });
                }
            }
    }
    static bool always_redir(string page, bool title)
    {
        var r = new XmlTextReader(new StringReader(site.GetStringAsync("https://ru.wikipedia.org/w/api.php?action=query&format=xml&prop=revisions&rvprop=ids|content&rvlimit=max&" + (title ? "titles=" :
            "pageids=") + page).Result));
        while (r.Read())
            if (r.Name == "rev" && r.NodeType == XmlNodeType.Element) {
                r.Read(); if (!redir_rgx.IsMatch(r.Value))
                    return false;
            }
        return true;
    }
    static void trans_namespace_moves()
    {
        var apatusers = new HashSet<string>();
        string result = "<center>{{Плавающая шапка таблицы}}{{shortcut|ВП:TRANSMOVE}}Красным выделены неавтопатрулируемые.{{clear}}\n{|class=\"standard sortable ts-stickytableheader\"\n!Дата!!Источник!!Название в ОП!!Переносчик!!Коммент";
        var r = new XmlTextReader(new StringReader(site.GetStringAsync("https://ru.wikipedia.org/w/api.php?action=query&list=logevents&format=xml&leprop=title|type|user|timestamp|comment|details&letype=move&lelimit=max").Result));
        while (r.Read())
            if (r.NodeType == XmlNodeType.Element && r.Name == "item") {
                string user = r.GetAttribute("user");
                if (!apatusers.Contains(user))
                    using (var rr = new XmlTextReader(new StringReader(site.GetStringAsync("https://ru.wikipedia.org/w/api.php?action=query&format=xml&list=users&usprop=rights&ususers=" + user).Result)))
                        while (rr.Read())
                            if (rr.Value == "autoreview" || rr.Value.Contains("patrol"))
                                apatusers.Add(user);
                string oldns = r.GetAttribute("ns"); if (oldns == "0") continue;
                string oldtitle = r.GetAttribute("title"); string date = r.GetAttribute("timestamp").Substring(5, 5); string comment = escape_comment(r.GetAttribute("comment"));
                r.Read(); string newns = r.GetAttribute("target_ns"); if (newns != "0") continue; string newtitle = r.GetAttribute("target_title");
                result += "\n|-" + (apatusers.Contains(user) ? "" : "style=\"background-color:#fcc\"") + "\n|" + date + "||[[:" + oldtitle + "]]||[[:" + newtitle + "]]||{{u|" + user + "}}||" + comment;
            }
        rsave("ВП:Страницы, перенесённые в пространство статей", result + "\n|}");
    }
    static void unlicensed_files()
    {
        var autocatfiles = new HashSet<string>(); var tagged_files = new HashSet<string>();
        var r = new XmlTextReader(new StringReader(site.GetStringAsync("https://ru.wikipedia.org/w/api.php?action=query&list=categorymembers&format=xml&cmtitle=Категория:Файлы:Без машиночитаемой лицензии&cmprop=title&cmlimit=50").Result));
            while (r.Read())
                if (r.Name == "cm")
                    autocatfiles.Add(r.GetAttribute("title"));

        r = new XmlTextReader(new StringReader(site.GetStringAsync("https://ru.wikipedia.org/w/api.php?action=query&list=embeddedin&format=xml&eititle=t:No_license&einamespace=6&eilimit=max").Result));
            while (r.Read())
                if (r.Name == "ei")
                    tagged_files.Add(r.GetAttribute("title"));

        autocatfiles.ExceptWith(tagged_files); foreach (var file in autocatfiles) { string pagetext = readpage(file); save("ru", file, "{{subst:nld}}\n" + pagetext, "вынос на КБУ файла без валидной лицензии"); }
    }
    static void unreviewed_in_nonmain_ns()
    {
        var nsnames = new Dictionary<int, string>() { { 0, "Статьи" }, { 6, "Файлы" }, { 10, "Шаблоны" }, { 14, "Категории" }, { 100, "Порталы" }, { 828, "Модули" } }; string result = "";
        foreach (var ns in nsnames.Keys)
            foreach (string type in new string[] { "nonredirects", "redirects" })
                if (!(ns == 0 && type == "nonredirects")) {
                    string cont = "", query = "https://ru.wikipedia.org/w/api.php?action=query&format=xml&list=unreviewedpages&urlimit=max&urnamespace=" + ns + "&urfilterredir=" + type, apiout;
                    result += "==" + (type == "nonredirects" ? nsnames[ns] : "=Редиректы=") + "==\n";
                    while (cont != null) {
                        apiout = (cont == "" ? site.GetStringAsync(query).Result : site.GetStringAsync(query + "&urcontinue=" + e(cont)).Result);
                        using (var r = new XmlTextReader(new StringReader(apiout))) {
                            r.WhitespaceHandling = WhitespaceHandling.None;
                            r.Read(); r.Read(); r.Read(); cont = r.GetAttribute("urcontinue");
                            while (r.Read())
                                if (r.Name == "p") {
                                    string title = r.GetAttribute("title");
                                    result += type == "nonredirects" ? "#[[:" + title + "]]\n" : "#[https://ru.wikipedia.org/w/index.php?title=" + title.Replace(" ", "_").Replace("%", "%25").Replace("&", "%26")
                                        .Replace("?", "%3F").Replace("+", "%2B").Replace("=", "%3D").Replace("\"", "%22") + "&redirect=no " + title + "]\n";
                                }
                        }
                    }
                }
        rsave("Проект:Патрулирование/Непроверенные вне ОП", result);
    }
    static void user_activity_stats_days()
    {
        var days = new Dictionary<string, int>(); var initialusers = readpage("Ш:User activity stats/users").Split('\n');
        foreach (var user in initialusers)
            if (!days.ContainsKey(user))
                days.Add(user, 1);
        foreach (string group in new string[] { "sysop", "bot" })
            using (var r = new XmlTextReader(new StringReader(site.GetStringAsync("https://ru.wikipedia.org/w/api.php?action=query&format=xml&list=allusers&aulimit=max&augroup=" + group).Result)))
                while (r.Read())
                    if (r.Name == "u" && !days.ContainsKey(r.GetAttribute("name")))
                        days.Add(r.GetAttribute("name"), 1);
        foreach (var u in days.Keys.ToList())
            using (var r = new XmlTextReader(new StringReader(site.GetStringAsync("https://ru.wikipedia.org/w/api.php?action=query&format=xml&list=usercontribs&uclimit=1&ucuser=" + e(u)).Result)))
                while (r.Read())
                    if (r.Name == "item") {
                        string ts = r.GetAttribute("timestamp"); int y = i(ts.Substring(0, 4)); int m = i(ts.Substring(5, 2)); int d = i(ts.Substring(8, 2)); days[u] = (now - new DateTime(y, m, d)).Days;
                    }
        string result = "{{#switch:{{{1}}}\n";
        foreach (var r in days.OrderBy(r => r.Value))
            result += "|" + r.Key + "=" + r.Value + "\n";
        rsave("Шаблон:User activity stats/days", result + "|}}");        
    }
    static void user_activity_stats_edits()
    {
        var edits = new Dictionary<string, int>(); var itemrgx = new Regex("<item");
        foreach (string tmplt in new string[] { "Участник покинул проект", "Вики-отпуск", "Userbox/Активность" }) {
            var r = new XmlTextReader(new StringReader(site.GetStringAsync("https://ru.wikipedia.org/w/api.php?action=query&format=xml&list=embeddedin&einamespace=2|3&eilimit=max&eititle=Ш:" + tmplt).Result));
            while (r.Read())
                if (r.NodeType == XmlNodeType.Element && r.Name == "ei") {
                    string user = r.GetAttribute("title");
                    if (!user.Contains("/"))
                        user = user.Substring(user.IndexOf(':') + 1);
                    else
                        user = user.Substring(user.IndexOf(':') + 1, user.IndexOf("/") - user.IndexOf(':') - 1);
                    if (!edits.ContainsKey(user))
                        edits.Add(user, 0);
                }
        }
        foreach (var v in edits.Keys.ToList()) {
            var res = site.GetStringAsync("https://ru.wikipedia.org/w/api.php?action=query&format=xml&list=usercontribs&uclimit=max&ucend=" + now.AddDays(-7).ToString("yyyy-MM-ddTHH:mm:ss") +
                "&ucprop=&ucuser=" + e(v)).Result;
            edits[v] = itemrgx.Matches(res).Count;
        }
        string result = "{{#switch:{{{1}}}\n";
        foreach (var v in edits.OrderByDescending(v => v.Value))
            if (v.Value > 0)
                result += "|" + v.Key + "=" + v.Value + "\n";
        rsave("Шаблон:User activity stats/edits", result + "|}}");
    }
    static void zsf_archiving()
    {
        var year = now.Year; string zsftext = readpage("ВП:Заявки на снятие флагов"); string initialtext = zsftext;
        var threadrgx = new Regex(@"\n\n==[^\n]*: флаг [^=]*==[^⇧]*===\s*Итог[^=]*===([^⇧]*)\((апат|пат|откат|загр|ПИ|ПФ|ПбП|инж|АИ|бот)\)\s*—\s*{{(за|против)([^⇧]*)⇧-->", RegexOptions.Singleline);
        var signature = new Regex(@"(\d\d:\d\d, \d{1,2} \w+ \d{4}) \(UTC\)"); var threads = threadrgx.Matches(zsftext);
        foreach (Match thread in threads) {
            string archivepage = ""; string threadtext = thread.Groups[0].Value; var summary = signature.Matches(thread.Groups[1].Value); var summary_discuss = signature.Matches(thread.Groups[4].Value);
            bool outdated = true;
            foreach (Match s in summary)
                if (now - DateTime.Parse(s.Groups[1].Value, new CultureInfo("ru-RU")) < new TimeSpan(2, 0, 0, 0))
                    outdated = false;
            foreach (Match s in summary_discuss)
                if (now - DateTime.Parse(s.Groups[1].Value, new CultureInfo("ru-RU")) < new TimeSpan(2, 0, 0, 0))
                    outdated = false;
            if (!outdated) continue;
            switch (thread.Groups[2].Value) {
                case "апат":
                case "пат":
                    archivepage = "Википедия:Заявки на снятие флагов/Архив/Патрулирующие/" + year; break;
                case "откат":
                    archivepage = "Википедия:Заявки на снятие флагов/Архив/Откатывающие/" + year; break;
                case "загр":
                    archivepage = "Википедия:Заявки на снятие флагов/Архив/Загружающие"; break;
                case "ПИ":
                    archivepage = "Википедия:Заявки на снятие флагов/Архив/Подводящие итоги/" + year; break;
                case "ПбП":
                case "ПФ":
                    archivepage = "Википедия:Заявки на снятие флагов/Архив/Переименовывающие"; break;
                case "инж":
                case "АИ":
                    archivepage = "Википедия:Заявки на снятие флагов/Архив/Инженеры и АИ"; break;
                case "бот":
                    archivepage = "Википедия:Заявки на снятие флагов/Архив/Нарушающие боты"; break;
                case "ванд":
                    archivepage = "Википедия:Заявки на снятие флагов/Архив/Вандалоборцы"; break;
                default: continue;
            }
            zsftext = zsftext.Replace(threadtext, "");
            try { string archivetext = readpage(archivepage); rsave(archivepage, archivetext + threadtext); } catch { rsave(archivepage, threadtext); }
        }
        if (zsftext != initialtext)
            rsave("Википедия:Заявки на снятие флагов", zsftext);
    }
    static void Main()
    {
        creds = new StreamReader((Environment.OSVersion.ToString().Contains("Windows") ? @"..\..\..\..\" : "") + "p").ReadToEnd().Split('\n'); creds[2] = creds[2].Replace("Disabled", "none");
        site = login("ru", creds[0], creds[1], creds[3]); site.DefaultRequestHeaders.Add("Accept", "text/csv"); now = DateTime.Now;
        try { cheka_update(); } catch (Exception e) { Console.WriteLine(e.ToString()); }
        try { new_pages(); } catch (Exception e) { Console.WriteLine(e.ToString()); }
        try { user_activity_stats_days(); } catch (Exception e) { Console.WriteLine(e.ToString()); }
        try { user_activity_stats_edits(); } catch (Exception e) { Console.WriteLine(e.ToString()); }
        try { flag_lists(); } catch (Exception e) { Console.WriteLine(e.ToString()); }
        try { redirs_deletion(); } catch (Exception e) { Console.WriteLine(e.ToString()); }
        try { astro_update(); } catch (Exception e) { Console.WriteLine(e.ToString()); }
        try { exclude_deleted_files(); } catch (Exception e) { Console.WriteLine(e.ToString()); }
        try { main_inc_bot(); } catch (Exception e) { Console.WriteLine(e.ToString()); }
        try { redirs_deletion(); } catch (Exception e) { Console.WriteLine(e.ToString()); }
        try { orphan_nonfree_files(); } catch (Exception e) { Console.WriteLine(e.ToString()); }
        try { unlicensed_files(); } catch (Exception e) { Console.WriteLine(e.ToString()); }
        try { outdated_templates(); } catch (Exception e) { Console.WriteLine(e.ToString()); }
        try { nonfree_files_in_nonmain_ns(); } catch (Exception e) { Console.WriteLine(e.ToString()); }
        try { unreviewed_in_nonmain_ns(); } catch (Exception e) { Console.WriteLine(e.ToString()); }
        try { trans_namespace_moves(); } catch (Exception e) { Console.WriteLine(e.ToString()); }
        try { zsf_archiving(); } catch (Exception e) { Console.WriteLine(e.ToString()); }
        try { deleted_and_moved_cats_containing_pages(); } catch (Exception e) { Console.WriteLine(e.ToString()); }
    }
}
