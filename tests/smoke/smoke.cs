#:property PublishAot=false
#:property JsonSerializerIsReflectionEnabledByDefault=true
// Сквозная проверка живого сайта: dotnet run tests/smoke/smoke.cs -- http://localhost:5180 [ник_модератора]
// Создаёт аккаунты со случайными паролями и в конце сам их удаляет.
// --keep=файл   оставить аккаунты и записать их в файл (не класть в репозиторий)
// --alive=файл  проверить, что оставленные аккаунты ещё входят
// --clean=файл  удалить оставленные аккаунты
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;

string? Option(string name) => args.FirstOrDefault(x => x.StartsWith(name + "="))?[(name.Length + 1)..];
var plain = args.Where(x => !x.StartsWith("--")).ToArray();
var site = plain.Length > 0 ? plain[0].TrimEnd('/') : "http://localhost:5180";
var moderator = plain.Length > 1 ? plain[1] : null;
int ok = 0, bad = 0;
void Check(string name, bool pass, string? info = null)
{
    if (pass) ok++; else bad++;
    Console.WriteLine($"{(pass ? "ДА " : "НЕТ")} {name}{(info is null ? "" : " — " + info)}");
}
var tag = Guid.NewGuid().ToString("N")[..6];
var users = new List<Client>();
var watch = Stopwatch.StartNew();

if ((Option("--alive") ?? Option("--clean")) is { } saved)
{
    foreach (var line in File.ReadAllLines(saved))
    {
        var u = new Client(site) { Nick = line.Split('\t')[0], Password = line.Split('\t')[1] };
        Check("Вход " + u.Nick, (await u.Login()).Url.EndsWith("/profile"));
        if (Option("--clean") is null) continue;
        await u.Form("/profile", "/profile?handler=Delete", new() { ["password"] = u.Password });
        Check("Удалён " + u.Nick, (await new Client(site) { Nick = u.Nick, Password = u.Password }.Login()).Html.Contains("не подходят"));
    }
    Console.WriteLine($"\nПройдено {ok}, не пройдено {bad}");
    return bad;
}

// 1. Страницы
var guest = new Client(site);
string[] slugs = ["board", "tests", "lastminute", "bullying", "teacher", "newcomer", "sleep", "grades"];
string[] pages = ["/", "/problems", "/stories", "/games", "/tips", "/teachers", "/rating", "/help", "/login", "/register", "/recover", "/healthz",
    .. slugs.Select(s => "/problems/" + s), .. slugs.Select(s => "/teachers/" + s),
    "/stories/first-word", "/stories/chat", "/stories/mark", "/stories/new-desk", "/games/night", "/games/board", "/games/memory"];
var codes = await Task.WhenAll(pages.Select(async p => (p, code: await guest.Status(p))));
Check($"Открываются все {pages.Length} открытых адресов", codes.All(c => c.code == 200), string.Join(", ", codes.Where(c => c.code != 200)));
var missing = await Task.WhenAll(new[] { "/nope", "/problems/nope", "/stories/nope", "/games/nope", "/teachers/nope", "/moderation/x" }.Select(guest.Status));
Check("Несуществующие адреса дают 404", missing.All(c => c == 404), string.Join(" ", missing));
foreach (var p in new[] { "/planner", "/profile", "/moderation" })
    Check($"Гостя с {p} отправляют на вход", (await guest.Get(p)).Url.Contains("/login"));

// 2. Регистрация и вход
var a = await NewUser("a");
Check("Регистрация создаёт аккаунт и код", a.Code is { Length: 14 });
Check("Профиль открывается", (await a.Get("/profile")).Html.Contains(a.Nick));
var twin = new Client(site) { Nick = a.Nick.ToUpper(), Password = Client.NewPassword() };
Check("Занятый ник не пускает", (await twin.Register()).Contains("уже занят"));
var weak = new Client(site) { Nick = "w_" + tag, Password = "1234567" };
Check("Короткий пароль отклонён", (await weak.Register()).Contains("не меньше 8"));
var again = new Client(site) { Nick = a.Nick, Password = "не тот пароль" };
Check("Неверный пароль не пускает", (await again.Login()).Html.Contains("не подходят"));
again.Password = a.Password;
Check("Верный пароль пускает", (await again.Login()).Url.EndsWith("/profile"));

// 3. Восстановление: старый вход должен перестать работать
var fresh = Client.NewPassword();
var rec = new Client(site);
var html = (await rec.Form("/recover", "/recover", new() { ["nick"] = a.Nick, ["code"] = a.Code!, ["password"] = fresh })).Html;
Check("Пароль меняется по коду", html.Contains("Пароль изменён"));
Check("Старый вход после смены пароля не действует", (await again.Get("/profile")).Url.Contains("/login"));
var reuse = await new Client(site).Form("/recover", "/recover", new() { ["nick"] = a.Nick, ["code"] = a.Code!, ["password"] = fresh });
Check("Использованный код второй раз не работает", reuse.Html.Contains("не подходят"));
a.Password = fresh;
Check("Вход с новым паролем", (await a.Login()).Url.EndsWith("/profile"));

// 4. Игры
var (code, _) = await a.Api("/api/games/night/start", null, csrf: false);
Check("Запрос без защитного ключа отклонён", code == 400);
var night = await Play(a, "night", v => Pick(v));
Check("«Ночь перед контрольной» доиграна", night.Done, $"{night.Score} очков за {night.Moves} ходов");
var board = await Play(a, "board", v => v.TryGetProperty("text", out _) ? new { choice = "0" } : new { choice = "next" });
Check("«Ответ у доски» доиграна", board.Done && board.Score % 10 == 0, $"{board.Score} очков");
var n = 0;
var memory = await Play(a, "memory", v => new { sequence = n++ < 6 ? v.GetProperty("sequence").Deserialize<int[]>() : [0] });
Check("«Шпаргалка»: 6 верных уровней дают 60", memory is { Done: true, Score: 60 }, $"{memory.Score}");
var (_, start) = await a.Api("/api/games/memory/start");
var id = start.GetProperty("id").GetString();
(code, _) = await a.Api($"/api/games/{id}/move", new { step = 0, choice = "x", score = 100, sequence = new[] { 99 } });
Check("Приписанные очки сервер не читает", code == 200);
(code, _) = await a.Api($"/api/games/{id}/move", new { step = 0, sequence = new[] { 1 } });
Check("Повтор того же хода отклонён", code == 400);
(code, _) = await guest.Api($"/api/games/{id}/move", new { step = 1, sequence = new[] { 1 } });
Check("Чужую игру продолжить нельзя", code == 404);
var profile = (await a.Get("/profile")).Html;
Check("Очки в профиле равны сумме лучших", profile.Contains($"<b>{night.Score + board.Score + memory.Score}</b>"), $"{night.Score}+{board.Score}+{memory.Score}");
Check("Ник появился в рейтинге", (await guest.Get("/rating")).Html.Contains(a.Nick));

// 5. Истории
(code, var story) = await a.Api("/api/stories/first-word/finish", new[] { 0, 0 });
Check("Конец истории сохранён", code == 200 && story.GetProperty("saved").GetBoolean());
(code, _) = await a.Api("/api/stories/first-word/finish", new[] { 0 });
Check("Недоигранная история не засчитана", code == 400);

// 6. Планировщик
var due = DateTime.UtcNow.AddHours(5).AddDays(6).ToString("yyyy-MM-dd");
html = (await a.Form("/planner", "/planner?handler=Add", new() { ["kind"] = "Test", ["subject"] = "Алгебра", ["title"] = "Квадратные уравнения", ["due"] = due, ["minutes"] = "180" })).Html;
Check("Контрольная разложена по дням", Regex.Count(html, "class=\"disc\"") >= 5 && html.Contains("Повторить всё и собраться"), $"дней: {Regex.Count(html, "class=\"disc\"")}");
var step = Regex.Match(html, "handler=Toggle.*?name=\"id\" value=\"(\\d+)\"", RegexOptions.Singleline).Groups[1].Value;
html = (await a.Form("/planner", "/planner?handler=Toggle", new() { ["id"] = step })).Html;
Check("Шаг отмечается сделанным", html.Contains("class=\"step done\""));
html = (await a.Form("/planner", "/planner?handler=Add", new() { ["kind"] = "Test", ["subject"] = "А", ["title"] = "Б", ["due"] = "2020-01-01", ["minutes"] = "60" })).Html;
Check("Прошедшая дата отклонена", html.Contains("уже прошёл"));

// 7. Советы, жалобы, модератор
async Task<string> Tip(Client c, string text) => (await c.Form("/tips", "/tips?handler=Add", new() { ["topic"] = "board", ["text"] = text, ["anonymous"] = "true", ["agree"] = "true" })).Html;
var tipText = $"Проверка {tag}: я рассказывал тему вслух дома, и стало спокойнее.";
Check("Совет опубликован", (await Tip(a, tipText)).Contains(tag));
html = (await guest.Get("/tips")).Html;
Check("Анонимный совет виден без ника", html.Contains(tag) && html.Contains("Без имени") && !html.Contains(a.Nick));
Check("Совет с именем и фамилией отклонён", (await Tip(a, "Меня поддержал Иван Петров, спасибо ему большое.")).Contains("имя или фамилия"));
Check("Тревожный текст ведёт к помощи", (await Tip(a, "Иногда мне кажется, что я не хочу жить дальше.")).Contains("tel:150"));
Check("HTML в совете показывается как текст", !(await Tip(a, $"<script>alert('{tag}')</script> проверка вставки кода")).Contains($"<script>alert('{tag}"));
var tipId = "";
for (var i = 0; i < 3; i++)
{
    var u = await NewUser("r" + i);
    html = (await u.Get("/tips")).Html;
    var at = html.IndexOf("Проверка " + tag, StringComparison.Ordinal);
    tipId = Regex.Match(html[at..], "data-id=\"(\\d+)\"").Groups[1].Value;
    await u.Form("/tips", "/tips?handler=Report", new() { ["id"] = tipId });
}
Check("После трёх жалоб совет скрыт", !(await guest.Get("/tips")).Html.Contains("Проверка " + tag));
Check("Обычный ученик не видит проверку", await a.Status("/moderation") == 404);
if (moderator is not null)
{
    var m = new Client(site) { Nick = moderator, Password = Client.NewPassword() };
    await m.Register(); users.Add(m);
    Check("Модератор видит жалобу", (await m.Get("/moderation")).Html.Contains("Проверка " + tag));
    await m.Form("/moderation", "/moderation?handler=Keep", new() { ["id"] = tipId });
    Check("Модератор вернул совет", (await guest.Get("/tips")).Html.Contains("Проверка " + tag));
}

// 8. Уборка: аккаунты удаляются вместе со всеми данными
if (Option("--keep") is { } keep)
    File.WriteAllLines(keep, users.Select(u => u.Nick + "\t" + u.Password));
else
{
    foreach (var u in users) await u.Form("/profile", "/profile?handler=Delete", new() { ["password"] = u.Password });
    Check("Удалённый аккаунт исчез из рейтинга и советов", !(await guest.Get("/rating")).Html.Contains(a.Nick) && !(await guest.Get("/tips")).Html.Contains(tag));
}
Console.WriteLine($"\nПройдено {ok}, не пройдено {bad}, время {watch.Elapsed.TotalSeconds:0} с");
return bad;

async Task<Client> NewUser(string prefix)
{
    var c = new Client(site) { Nick = $"t{prefix}_{tag}", Password = Client.NewPassword() };
    await c.Register(); users.Add(c);
    return c;
}
static object Pick(JsonElement v)
{
    var ids = v.GetProperty("actions").EnumerateArray().Select(x => x.GetProperty("id").GetString()!).ToList();
    string[] plan = ["later", "mute", "mark", "dinner", "hard", "walk", "tasks", "ask", "bag"];
    return new { choice = plan.FirstOrDefault(ids.Contains) is { } p && !(p is "hard" or "walk" or "tasks" && v.GetProperty("time").GetString()!.CompareTo("22:00") >= 0) ? p : "sleep" };
}
static async Task<(bool Done, int Score, int Moves)> Play(Client c, string kind, Func<JsonElement, object> choose)
{
    var (_, s) = await c.Api($"/api/games/{kind}/start");
    for (var i = 0; i < 60; i++)
    {
        var body = JsonSerializer.SerializeToNode(choose(s.GetProperty("view")))!.AsObject();
        body["step"] = s.GetProperty("step").GetInt32();
        (var code, s) = await c.Api($"/api/games/{s.GetProperty("id").GetString()}/move", body);
        if (code != 200) return (false, code, i);
        if (s.GetProperty("finished").GetBoolean()) return (true, s.GetProperty("score").GetInt32(), i + 1);
    }
    return (false, -1, 60);
}

class Client(string site)
{
    readonly HttpClient http = new(new HttpClientHandler { CookieContainer = new CookieContainer() }) { Timeout = TimeSpan.FromSeconds(90) };
    public string Nick = "", Password = "";
    public string? Code;
    public static string NewPassword() => "Aa1-" + Guid.NewGuid().ToString("N");
    public async Task<int> Status(string p) => (int)(await http.GetAsync(site + p)).StatusCode;
    public async Task<(string Url, string Html)> Get(string p)
    {
        var r = await http.GetAsync(site + p);
        return (r.RequestMessage!.RequestUri!.AbsolutePath, WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync()).Replace("\r", ""));
    }
    async Task<string> Token(string page) => Regex.Match(await http.GetStringAsync(site + page), "name=\"csrf\" content=\"([^\"]+)").Groups[1].Value;
    public async Task<(string Url, string Html)> Form(string page, string action, Dictionary<string, string> data)
    {
        data["__RequestVerificationToken"] = await Token(page);
        var r = await http.PostAsync(site + action, new FormUrlEncodedContent(data));
        var raw = await r.Content.ReadAsStringAsync();
        return (r.RequestMessage!.RequestUri!.AbsolutePath, raw.Contains("&lt;script") ? raw : WebUtility.HtmlDecode(raw));
    }
    public async Task<string> Register()
    {
        var html = (await Form("/register", "/register", new() { ["nick"] = Nick, ["password"] = Password })).Html;
        var m = Regex.Match(html, "class=\"code\">([A-Z0-9-]+)<");
        if (m.Success) Code = m.Groups[1].Value;
        return html;
    }
    public Task<(string Url, string Html)> Login() => Form("/login", "/login", new() { ["nick"] = Nick, ["password"] = Password });
    public async Task<(int, JsonElement)> Api(string path, object? body = null, bool csrf = true)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, site + path) { Content = JsonContent.Create(body ?? new { }) };
        if (csrf) req.Headers.Add("X-CSRF", await Token("/help"));
        var r = await http.SendAsync(req);
        var text = await r.Content.ReadAsStringAsync();
        return ((int)r.StatusCode, text.StartsWith('{') ? JsonDocument.Parse(text).RootElement.Clone() : default);
    }
}
