using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using System.Xml.Serialization;
using Microsoft.Win32;

public class Game
{
    public string Path;
    public long Total;
    public long Today;
    [XmlIgnore] public long Session;
    [XmlIgnore] public bool Counting;

    public void Update(bool running, bool active, long elapsed)
    {
        if (!running) Session = 0;
        else if (active && Counting)
        {
            Total += elapsed;
            Today += elapsed;
            Session += elapsed;
        }
        Counting = running && active;
    }
}

public class History
{
    public DateTime Day = DateTime.Today;
    public bool OnlyActive;
    public string Language = "ru";
    public List<Game> Games = new List<Game>();

    public void CheckDate()
    {
        if (Day == DateTime.Today) return;
        Day = DateTime.Today;
        foreach (var game in Games) game.Today = 0;
    }

    public static History Load(string file)
    {
        if (!File.Exists(file)) return new History();
        using (var stream = File.OpenRead(file))
            return (History)new XmlSerializer(typeof(History)).Deserialize(stream);
    }

    public void Save(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        using (var stream = File.Create(file + ".tmp"))
            new XmlSerializer(typeof(History)).Serialize(stream, this);
        if (File.Exists(file)) File.Replace(file + ".tmp", file, file + ".bak");
        else File.Move(file + ".tmp", file);
    }
}

sealed class TrayMenu : ContextMenuStrip
{
    const int ToolWindow = 0x80;

    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            parameters.ExStyle |= ToolWindow;
            return parameters;
        }
    }
}

sealed class TrayOwner : NativeWindow, IDisposable
{
    public TrayOwner()
    {
        CreateHandle(new CreateParams { ExStyle = 0x80, Style = unchecked((int)0x80000000) });
    }

    public void Dispose()
    {
        DestroyHandle();
    }
}

class HowHourInGames : ApplicationContext
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static readonly string FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HowHourInGames", "history.xml");
    readonly History history = History.Load(FileName);
    readonly TrayMenu menu = new TrayMenu();
    readonly TrayOwner owner;
    readonly NotifyIcon tray = new NotifyIcon();
    readonly ToolStripMenuItem header = new ToolStripMenuItem();
    readonly ToolStripMenuItem language = new ToolStripMenuItem();
    readonly ToolStripMenuItem russian = new ToolStripMenuItem("Русский");
    readonly ToolStripMenuItem english = new ToolStripMenuItem("English");
    readonly ToolStripMenuItem add = new ToolStripMenuItem();
    readonly ToolStripMenuItem active = new ToolStripMenuItem();
    readonly ToolStripMenuItem startup = new ToolStripMenuItem();
    readonly ToolStripMenuItem exit = new ToolStripMenuItem();
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    long last, saved;
    bool failed, disposed;

    [DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr window, out int id);

    [STAThread]
    static void Main(string[] args)
    {
        bool first;
        using (var instance = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\HowHourInGames.Open", out first))
        {
            if (!first) return;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var owner = new TrayOwner())
            try
            {
                using (var app = new HowHourInGames(owner))
                {
                    Application.Run(app);
                }
            }
            catch (Exception e) { MessageBox.Show(owner, e.Message, "HowHourInGames"); }
        }
    }

    [DllImport("user32.dll")]
    static extern bool SetForegroundWindow(IntPtr handle);

    HowHourInGames(TrayOwner owner)
    {
        this.owner = owner;
        tray.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? (Icon)SystemIcons.Application.Clone();

        menu.ShowImageMargin = false;
        menu.ShowCheckMargin = true;
        header.Font = new Font(menu.Font, FontStyle.Bold);
        menu.Items.Add(header);
        menu.Items.Add(separator);
        add.Click += delegate { AddGame(); };
        menu.Items.Add(add);
        active.Checked = history.OnlyActive;
        active.Click += delegate {
            active.Checked = history.OnlyActive = !history.OnlyActive;
            RefreshTimes();
            Save();
        };
        menu.Items.Add(active);
        startup.Checked = Registry.GetValue(@"HKEY_CURRENT_USER\" + RunKey, "HowHourInGames", null) != null;
        startup.Click += delegate {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (startup.Checked) key.DeleteValue("HowHourInGames", false);
                    else key.SetValue("HowHourInGames", "\"" + Application.ExecutablePath + "\" --tray");
                    startup.Checked = !startup.Checked;
                }
            }
            catch (Exception e) { MessageBox.Show(owner, e.Message, "HowHourInGames"); }
        };
        menu.Items.Add(startup);
        russian.Click += delegate { SetLanguage("ru"); };
        english.Click += delegate { SetLanguage("en"); };
        language.DropDownItems.AddRange(new ToolStripItem[] { russian, english });
        menu.Items.Add(language);
        menu.Items.Add(new ToolStripSeparator());
        exit.Click += delegate { ExitThread(); };
        menu.Items.Add(exit);
        TranslateMenu();
        foreach (var game in history.Games) AddRow(game);
        tray.ContextMenuStrip = menu;
        tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowMenu(); };
        RefreshTimes();
        tray.Visible = true;
        timer.Interval = 1000;
        timer.Tick += delegate {
            RefreshTimes();
            if (last - saved >= 15000 && history.Games.Count > 0) Save();
        };
        timer.Start();
    }

    string Localize(string ru, string en)
    {
        return history.Language == "en" ? en : ru;
    }

    void TranslateMenu()
    {
        language.Text = Localize("Язык", "Language");
        english.Checked = history.Language == "en";
        russian.Checked = !english.Checked;
        add.Text = Localize("Добавить EXE…", "Add EXE…");
        active.Text = Localize("Только активное окно", "Only count time in the active window");
        startup.Text = Localize("Запускать при входе в Windows", "Start with Windows");
        exit.Text = Localize("Выход", "Exit");
    }

    void SetLanguage(string code)
    {
        history.Language = code;
        TranslateMenu();
        Save();
        RefreshTimes();
    }

    void ShowMenu()
    {
        SetForegroundWindow(owner.Handle);
        menu.Show(Cursor.Position, ToolStripDropDownDirection.AboveLeft);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !disposed)
        {
            disposed = true;
            timer.Dispose();
            Save();
            tray.Visible = false;
            tray.Icon.Dispose();
            tray.Dispose();
            menu.Dispose();
        }
        base.Dispose(disposing);
    }

    readonly ToolStripSeparator separator = new ToolStripSeparator();
    void AddRow(Game game)
    {
        var item = new ToolStripMenuItem { ToolTipText = game.Path };
        item.DropDownItems.Add(new ToolStripMenuItem());
        item.DropDownItems.Add(new ToolStripMenuItem());
        item.DropDownItems.Add(new ToolStripMenuItem());
        item.DropDownItems.Add(new ToolStripSeparator());
        item.DropDownItems.Add("", null, delegate {
            var prompt = string.Format(Localize("Удалить {0} вместе со статистикой?", "Remove {0} and its statistics?"), Path.GetFileName(game.Path));
            if (MessageBox.Show(owner, prompt, "HowHourInGames", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            history.Games.Remove(game);
            menu.Items.Remove(item);
            item.Dispose();
            RefreshTimes();
            Save();
        });
        menu.Items.Insert(menu.Items.IndexOf(separator), item);
    }

    void AddGame()
    {
        using (var dialog = new OpenFileDialog { Title = add.Text.TrimEnd('…'), Filter = Localize("Программы (*.exe)", "Programs (*.exe)") + "|*.exe", Multiselect = true })
        {
            if (dialog.ShowDialog(owner) != DialogResult.OK) return;
            foreach (var path in dialog.FileNames)
            {
                if (history.Games.Any(g => String.Equals(g.Path, path, StringComparison.OrdinalIgnoreCase))) continue;
                var game = new Game { Path = path };
                history.Games.Add(game);
                AddRow(game);
            }
            RefreshTimes();
            Save();
        }
    }

    static string FormatTime(long ms)
    {
        return String.Format("{0:00}:{1:00}:{2:00}",ms/3600000,ms/60000%60,ms/1000%60);
    }

    void RefreshTimes()
    {
        long now = clock.ElapsedMilliseconds;
        long elapsed = now - last;
        last = now;
        if (elapsed > 5000) elapsed = 0;
        history.CheckDate();
        int foreground;
        GetWindowThreadProcessId(GetForegroundWindow(),out foreground);
        int count = 0;
        for (int i = 0; i < history.Games.Count; i++)
        {
            var game = history.Games[i];
            bool running = false, focused = false, denied = false;
            foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(game.Path)))
            using (process)
            {
                try
                {
                    if (!String.Equals(process.MainModule.FileName,game.Path,StringComparison.OrdinalIgnoreCase)) continue;
                    running = true;
                    focused |= process.Id == foreground;
                }
                catch (System.ComponentModel.Win32Exception) { denied = true; }
                catch (InvalidOperationException) {}
            }
            game.Update(running,focused || !history.OnlyActive,elapsed);
            if (game.Counting) count++;
            var row = (ToolStripMenuItem)menu.Items[i + 1];
            string state = game.Counting ? Localize("Идёт отсчёт", "Tracking") : running ? Localize("В фоне", "In background") : denied ? Localize("Нет доступа", "Access denied") : Localize("Закрыта", "Closed");
            string name = Path.GetFileName(game.Path).Replace("&", "&&");
            row.Text = name + "     " + state + "     " + FormatTime(running ? game.Session : game.Total);
            row.ForeColor = game.Counting ? Color.SeaGreen : SystemColors.MenuText;
            row.DropDownItems[4].Text = Localize("Удалить из списка", "Remove from list");
            row.DropDownItems[0].Text = Localize("Сеанс       ", "Session    ") + FormatTime(game.Session);
            row.DropDownItems[1].Text = Localize("Сегодня    ", "Today       ") + FormatTime(game.Today);
            row.DropDownItems[2].Text = Localize("Всего        ", "Total         ") + FormatTime(game.Total);
        }
        header.Text = failed ? Localize("Ошибка сохранения", "Save failed") : history.Games.Count == 0 ? Localize("HowHourInGames · Список пуст", "HowHourInGames · No games added") :
            string.Format(Localize("HowHourInGames · Активно {0} из {1}", "HowHourInGames · Tracking {0} of {1}"), count, history.Games.Count);
        tray.Text = header.Text;
    }

    void Save()
    {
        saved = last;
        try { history.Save(FileName); failed = false; }
        catch (IOException) { failed = true; }
        catch (UnauthorizedAccessException) { failed = true; }
    }
}
