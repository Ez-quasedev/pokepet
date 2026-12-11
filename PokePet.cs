using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Media;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace PokePet
{
    public enum BehaviorMode
    {
        Corner = 0,
        Roam = 1,
        Pinned = 2
    }

    public enum SpriteStyle
    {
        Hgss = 0,
        GbaFireRed = 1,
        GbaEmerald = 2,
        GbcCrystal = 3,
        BwAnimated = 4
    }

    public enum ParticleKind
    {
        Heart,
        Spark,
        Flame,
        Bubble,
        Leaf,
        Star,
        Note,
        Zzz,
        Berry,
        Ghost
    }

    public class PokemonSpecies
    {
        public int Id;
        public string Name;
        public string MoveName;
        public ParticleKind SpecialParticle;
        public Color AccentColor;
        public string[] PetLines;
        public string[] IdleLines;
        public string[] SpecialLines;

        public PokemonSpecies(int id, string name, string moveName, ParticleKind specialParticle, Color accentColor, string[] petLines, string[] idleLines, string[] specialLines)
        {
            Id = id;
            Name = name;
            MoveName = moveName;
            SpecialParticle = specialParticle;
            AccentColor = accentColor;
            PetLines = petLines;
            IdleLines = idleLines;
            SpecialLines = specialLines;
        }
    }

    public class SpriteFrame
    {
        public Bitmap Normal;
        public Bitmap Flipped;
        public int DelayMs;
    }

    public class Particle
    {
        public float X;
        public float Y;
        public float Vx;
        public float Vy;
        public float Life;
        public float MaxLife;
        public float Size;
        public Color Color;
        public ParticleKind Kind;
        public float Phase;
    }

    public class PetState
    {
        public int PokemonId = 25;
        public SpriteStyle Style = SpriteStyle.Hgss;
        public bool IsShiny = false;
        public int Level = 1;
        public int Xp = 0;
        public int Happiness = 85;
        public int Fullness = 85;
        public int Energy = 90;
        public BehaviorMode Behavior = BehaviorMode.Corner;
        public float Scale = 2.0f;
        public bool SoundEnabled = true;
        public bool AutoChatEnabled = true;
        public bool TopMost = true;
        public int SavedX = -99999;
        public int SavedY = -99999;
    }

    public static class SoundSynth
    {
        private static void PlayTonesAsync(double[,] notes)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    int sampleRate = 22050;
                    int noteCount = notes.GetLength(0);
                    int totalSamples = 0;
                    for (int i = 0; i < noteCount; i++)
                    {
                        totalSamples += (int)(sampleRate * (notes[i, 1] / 1000.0));
                    }

                    int dataSize = totalSamples * 2;
                    using (MemoryStream ms = new MemoryStream(44 + dataSize))
                    using (BinaryWriter bw = new BinaryWriter(ms))
                    {
                        bw.Write(Encoding.ASCII.GetBytes("RIFF"));
                        bw.Write(36 + dataSize);
                        bw.Write(Encoding.ASCII.GetBytes("WAVE"));
                        bw.Write(Encoding.ASCII.GetBytes("fmt "));
                        bw.Write(16);
                        bw.Write((short)1);
                        bw.Write((short)1);
                        bw.Write(sampleRate);
                        bw.Write(sampleRate * 2);
                        bw.Write((short)2);
                        bw.Write((short)16);
                        bw.Write(Encoding.ASCII.GetBytes("data"));
                        bw.Write(dataSize);

                        for (int i = 0; i < noteCount; i++)
                        {
                            double freq = notes[i, 0];
                            int samples = (int)(sampleRate * (notes[i, 1] / 1000.0));
                            double volume = notes[i, 2];
                            for (int s = 0; s < samples; s++)
                            {
                                double t = (double)s / sampleRate;
                                double env = 1.0;
                                double progress = (double)s / samples;
                                if (progress < 0.08) env = progress / 0.08;
                                else if (progress > 0.7) env = (1.0 - progress) / 0.3;

                                double wave = 0;
                                if (freq > 0)
                                {
                                    // Soft retro square/triangle blend
                                    double phase = 2.0 * Math.PI * freq * t;
                                    double sine = Math.Sin(phase);
                                    double sq = sine >= 0 ? 1.0 : -1.0;
                                    wave = (sine * 0.65 + sq * 0.35);
                                }
                                short sample = (short)(wave * env * volume * 11000.0);
                                bw.Write(sample);
                            }
                        }

                        ms.Position = 0;
                        using (SoundPlayer sp = new SoundPlayer(ms))
                        {
                            sp.PlaySync();
                        }
                    }
                }
                catch
                {
                }
            });
        }

        public static void PlayPet()
        {
            PlayTonesAsync(new double[,] {
                { 659.25, 65, 0.7 },
                { 880.00, 95, 0.8 }
            });
        }

        public static void PlayEat()
        {
            PlayTonesAsync(new double[,] {
                { 523.25, 55, 0.7 },
                { 0, 25, 0 },
                { 659.25, 55, 0.7 },
                { 783.99, 90, 0.8 }
            });
        }

        public static void PlaySpecial()
        {
            PlayTonesAsync(new double[,] {
                { 587.33, 55, 0.75 },
                { 783.99, 55, 0.8 },
                { 1046.50, 120, 0.85 }
            });
        }

        public static void PlayLevelUp()
        {
            PlayTonesAsync(new double[,] {
                { 523.25, 80, 0.8 },
                { 659.25, 80, 0.8 },
                { 783.99, 80, 0.8 },
                { 1046.50, 180, 0.9 }
            });
        }

        public static void PlaySleep()
        {
            PlayTonesAsync(new double[,] {
                { 523.25, 110, 0.5 },
                { 392.00, 160, 0.45 }
            });
        }
    }

    public class PetForm : Form
    {
        // Win32 Layered Window P/Invoke
        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int x;
            public int y;
            public POINT(int x, int y) { this.x = x; this.y = y; }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SIZE
        {
            public int cx;
            public int cy;
            public SIZE(int cx, int cy) { this.cx = cx; this.cy = cy; }
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct BLENDFUNCTION
        {
            public byte BlendOp;
            public byte BlendFlags;
            public byte SourceConstantAlpha;
            public byte AlphaFormat;
        }

        private const int WS_EX_LAYERED = 0x00080000;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const byte AC_SRC_OVER = 0x00;
        private const byte AC_SRC_ALPHA = 0x01;
        private const int ULW_ALPHA = 0x02;

        [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pprSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);

        [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern IntPtr CreateCompatibleDC(IntPtr hDC);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll", ExactSpelling = true)]
        private static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool DeleteObject(IntPtr hObject);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        private const int CanvasWidth = 340;
        private const int CanvasHeight = 320;
        private const int GroundOffsetBottom = 10;

        private readonly string _appDir;
        private readonly string _spritesDir;
        private readonly string _statePath;
        private readonly Random _rng = new Random();
        private readonly List<PokemonSpecies> _speciesList = new List<PokemonSpecies>();
        private readonly List<Particle> _particles = new List<Particle>();
        private readonly List<SpriteFrame> _frames = new List<SpriteFrame>();

        private PetState _state = new PetState();
        private PokemonSpecies _currentSpecies;
        private int _frameIndex = 0;
        private double _frameTimerMs = 0;

        // Position & physics
        private float _posX;
        private float _posY;
        private float _velY = 0;
        private bool _facingRight = false; // Gen 5 sprites face left by default
        private float _hopY = 0;
        private float _hopVy = 0;
        private float _squash = 1.0f;
        private float _animClock = 0;
        private float _cornerAnchorX;

        // AI & Interaction states
        private bool _isSleeping = false;
        private bool _isDragging = false;
        private bool _dragMoved = false;
        private Point _dragStartMouse;
        private Point _dragStartForm;
        private DateTime _lastInteraction = DateTime.Now;
        private DateTime _lastStatTick = DateTime.Now;
        private DateTime _lastAutoChat = DateTime.Now;
        private DateTime _lastClickTime = DateTime.MinValue;
        private float _walkTimerSec = 0;
        private float _idleTimerSec = 4.0f;
        private int _walkDir = 0;
        private float _zzzCooldown = 0;
        private float _berryTimer = 0;
        private float _berryY = 0;
        private bool _isHovering = false;

        // Speech bubble
        private string _speechText = "";
        private float _speechTimerSec = 0;

        // UI components
        private System.Windows.Forms.Timer _tickTimer;
        private NotifyIcon _trayIcon;
        private ContextMenuStrip _menu;
        private ToolStripMenuItem _miHeader;
        private ToolStripMenuItem _miStats;
        private ToolStripMenuItem _miSleep;
        private ToolStripMenuItem _miShiny;
        private ToolStripMenuItem _miSound;
        private ToolStripMenuItem _miAutoChat;
        private ToolStripMenuItem _miTopMost;
        private ToolStripMenuItem _miStartup;
        private ToolStripMenuItem _miBehCorner;
        private ToolStripMenuItem _miBehRoam;
        private ToolStripMenuItem _miBehPinned;
        private ToolStripMenuItem _miSizeSmall;
        private ToolStripMenuItem _miSizeMed;
        private ToolStripMenuItem _miSizeLarge;
        private ToolStripMenuItem _miStyleHgss;
        private ToolStripMenuItem _miStyleGbaFr;
        private ToolStripMenuItem _miStyleGbaEm;
        private ToolStripMenuItem _miStyleGbc;
        private ToolStripMenuItem _miStyleBw;
        private Dictionary<int, ToolStripMenuItem> _speciesMenuItems = new Dictionary<int, ToolStripMenuItem>();

        private Bitmap _canvas;
        private DateTime _lastTickTime = DateTime.Now;
        private bool _isHiddenByUser = false;

        public PetForm()
        {
            _appDir = AppDomain.CurrentDomain.BaseDirectory;
            _spritesDir = Path.Combine(_appDir, "sprites");
            _statePath = Path.Combine(_appDir, "save.ini");

            this.FormBorderStyle = FormBorderStyle.None;
            this.ShowInTaskbar = false;
            this.StartPosition = FormStartPosition.Manual;
            this.Width = CanvasWidth;
            this.Height = CanvasHeight;

            InitSpeciesCatalog();
            LoadState();
            this.TopMost = _state.TopMost;

            _canvas = new Bitmap(CanvasWidth, CanvasHeight, PixelFormat.Format32bppPArgb);

            BuildMenu();
            BuildTrayIcon();
            SelectPokemon(_state.PokemonId, false);
            InitPosition();

            this.MouseDown += OnPetMouseDown;
            this.MouseMove += OnPetMouseMove;
            this.MouseUp += OnPetMouseUp;
            this.MouseEnter += delegate { _isHovering = true; };
            this.MouseLeave += delegate { _isHovering = false; };
            this.FormClosing += OnPetFormClosing;

            _tickTimer = new System.Windows.Forms.Timer();
            _tickTimer.Interval = 33; // ~30 FPS
            _tickTimer.Tick += OnTick;
            _tickTimer.Start();

            ShowSpeech("Oi! " + _currentSpecies.Name + " chegou!", 4.5f);
            SpawnParticles(ParticleKind.Spark, 6, _currentSpecies.AccentColor);
            if (_state.SoundEnabled) SoundSynth.PlayPet();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_LAYERED | WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        private void InitSpeciesCatalog()
        {
            _speciesList.Add(new PokemonSpecies(
                25, "Pikachu", "Choque do Trovão", ParticleKind.Spark, Color.FromArgb(255, 210, 40),
                new string[] { "Pika! Pika! ♥", "Pikaaa~ adorando!", "Chuuu! Faz mais carinho!", "Tô super feliz!" },
                new string[] { "Pika... tô aqui no cantinho!", "Já bebeu água hoje?", "Bora focar, tô torcendo por você!", "Pika pi! Tudo tranquilo?" },
                new string[] { "PIKAAAA-CHUUU!! ⚡", "Choque do Trovão!!" }
            ));
            _speciesList.Add(new PokemonSpecies(
                4, "Charmander", "Brasa", ParticleKind.Flame, Color.FromArgb(255, 115, 45),
                new string[] { "Char! Char! ♥", "Minha chama tá forte hoje!", "Oba, carinho!", "Quentinho e feliz!" },
                new string[] { "Char... mantendo o fogo aceso!", "Se precisar de energia, tô aqui!", "Bora mandar ver hoje!", "Não esquece de descansar!" },
                new string[] { "CHARMANDER!! Brasa!", "Fogo total!!" }
            ));
            _speciesList.Add(new PokemonSpecies(
                1, "Bulbasaur", "Folha Navalha", ParticleKind.Leaf, Color.FromArgb(80, 200, 110),
                new string[] { "Bulba! Bulba! ♥", "Saur~ que delícia!", "Tô me sentindo ótimo!", "Adoro quando você passa aqui!" },
                new string[] { "Bulba... curtindo a paz do cantinho.", "Respira fundo e segue firme!", "Solzinho imaginário tá bom...", "Já tomou uma aguinha?" },
                new string[] { "BULBASAUR!! Folha Navalha!", "Natureza em ação!" }
            ));
            _speciesList.Add(new PokemonSpecies(
                7, "Squirtle", "Jato de Bolhas", ParticleKind.Bubble, Color.FromArgb(70, 180, 255),
                new string[] { "Squirtle! Squirtle! ♥", "Tamo junto!", "Que carinho maneiro!", "Tô na maior boa!" },
                new string[] { "Squirtle... lembra de beber água!", "Só de boas no cantinho.", "Esquadrão Squirtle na área!", "Mandando bem demais!" },
                new string[] { "SQUIRTLE!! Bolhas!", "Hora de refrescar!" }
            ));
            _speciesList.Add(new PokemonSpecies(
                133, "Eevee", "Estrela Cadente", ParticleKind.Star, Color.FromArgb(215, 155, 95),
                new string[] { "Vee! Vee! ♥", "Eeevee~ que fofo!", "Rabo abanando de alegria!", "Adorei!!" },
                new string[] { "Vee... o que vamos fazer agora?", "Tô aqui te fazendo companhia!", "Em qual será que eu evoluo?", "Pausa pra esticar as costas!" },
                new string[] { "EEVEE!! Estrela Cadente!", "Brilho máximo!" }
            ));
            _speciesList.Add(new PokemonSpecies(
                94, "Gengar", "Bola Sombria", ParticleKind.Ghost, Color.FromArgb(165, 105, 240),
                new string[] { "Gengaaar! Hehe ♥", "Haha, até fantasma gosta de carinho!", "Buu! Brincadeira~", "Tô de bom humor hoje!" },
                new string[] { "Hehehe... só observando seu PC.", "Relaxa, não vou assustar seus arquivos!", "Cantinho bem confortável esse.", "Bora terminar essas tarefas!" },
                new string[] { "GENGAAAR!! Bola Sombria!", "Hehehe, toma essa!" }
            ));
            _speciesList.Add(new PokemonSpecies(
                143, "Snorlax", "Descanso Épico", ParticleKind.Zzz, Color.FromArgb(95, 160, 195),
                new string[] { "Snooor... ♥", "Hmm... que carinho bom...", "Tem alguma berry aí?", "Zzz... ops, acordei feliz!" },
                new string[] { "Snor... pensando em comida.", "Fazer uma pausa faz bem viu...", "Esse cantinho é perfeito pra cochilar.", "Já almoçou direitinho?" },
                new string[] { "SNORLAAAX!! Hiper Bocejo!", "Impacto fofinho!" }
            ));
            _speciesList.Add(new PokemonSpecies(
                39, "Jigglypuff", "Canção", ParticleKind.Note, Color.FromArgb(255, 145, 195),
                new string[] { "Jiggly~ ♥", "Puff! Obrigada pelo carinho!", "Vou cantar pra você!", "Que alegria!!" },
                new string[] { "Jiggly... ♪♫ lá lá lá...", "Se dormir, não vou rabiscar sua tela!", "Ritmo bom hoje!", "Tô aqui cantando baixinho ♪" },
                new string[] { "Jigglypuff~ ♪♫", "Show particular no cantinho!" }
            ));
            _speciesList.Add(new PokemonSpecies(
                258, "Mudkip", "Jato d'Água", ParticleKind.Bubble, Color.FromArgb(65, 170, 245),
                new string[] { "Mud! Kip! ♥", "Kip kip! Que legal!", "Fiquei super animado!", "Obaaa!!" },
                new string[] { "Mudkip... de olho em tudo!", "Você gosta de Mudkips?", "Hidrate-se! Kip!", "Tô pronto pra aventura!" },
                new string[] { "MUDKIP!! Jato d'Água!", "Splash!!" }
            ));
            _speciesList.Add(new PokemonSpecies(
                151, "Mew", "Psíquico", ParticleKind.Star, Color.FromArgb(255, 160, 215),
                new string[] { "Mew! Mew! ♥", "Flutuando de felicidade!", "Mew~ que carinho mágico!", "Adorei!" },
                new string[] { "Mew... flutuando no seu cantinho.", "Um pouco de magia pro seu dia!", "Curioso com o que você tá fazendo...", "Mew~ tudo vai dar certo!" },
                new string[] { "MEW!! Brilho Psíquico!", "Magia pura!!" }
            ));
        }

        private PokemonSpecies FindSpecies(int id)
        {
            for (int i = 0; i < _speciesList.Count; i++)
            {
                if (_speciesList[i].Id == id) return _speciesList[i];
            }
            return _speciesList[0];
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            RenderFrame();
        }

        private Rectangle GetCurrentWorkArea()
        {
            Point center = new Point((int)(_posX + CanvasWidth / 2f), (int)(_posY + CanvasHeight / 2f));
            return Screen.FromPoint(center).WorkingArea;
        }

        private void InitPosition()
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            _cornerAnchorX = wa.Right - (CanvasWidth / 2f) - 75f;
            float groundY = wa.Bottom - CanvasHeight + GroundOffsetBottom;

            if (_state.SavedX > -50000 && _state.SavedY > -50000)
            {
                Rectangle savedWa = Screen.FromPoint(new Point(_state.SavedX + CanvasWidth / 2, _state.SavedY + CanvasHeight / 2)).WorkingArea;
                float minX = savedWa.Left + 55f - (CanvasWidth / 2f);
                float maxX = savedWa.Right - 55f - (CanvasWidth / 2f);
                float savedGroundY = savedWa.Bottom - CanvasHeight + GroundOffsetBottom;
                _posX = Clamp(_state.SavedX, minX, maxX);
                if (_state.Behavior == BehaviorMode.Pinned)
                {
                    _posY = Clamp(_state.SavedY, savedWa.Top - 80, savedGroundY);
                }
                else
                {
                    _posY = savedGroundY;
                }
                if (_state.Behavior == BehaviorMode.Corner)
                {
                    _cornerAnchorX = _posX;
                }
            }
            else
            {
                _posX = _cornerAnchorX;
                _posY = groundY;
            }

            this.Location = new Point((int)_posX, (int)_posY);
        }

        private void SnapToCorner()
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            _cornerAnchorX = wa.Right - (CanvasWidth / 2f) - 75f;
            _posX = _cornerAnchorX;
            _posY = wa.Bottom - CanvasHeight + GroundOffsetBottom;
            _velY = 0;
            _walkDir = 0;
            _facingRight = false;
            ShowSpeech("Voltei pro meu cantinho!", 3.0f);
            SaveState();
        }

        private void SelectPokemon(int id, bool announce)
        {
            _currentSpecies = FindSpecies(id);
            _state.PokemonId = _currentSpecies.Id;
            LoadSpriteFrames();
            UpdateMenuChecks();
            if (announce)
            {
                _isSleeping = false;
                _hopVy = -6.5f;
                ShowSpeech(_currentSpecies.Name + " escolhido!" + (_state.IsShiny ? " (Shiny ✨)" : ""), 3.5f);
                SpawnParticles(_currentSpecies.SpecialParticle, 8, _currentSpecies.AccentColor);
                if (_state.SoundEnabled) SoundSynth.PlaySpecial();
                SaveState();
            }
        }

        private void DisposeFrames()
        {
            for (int i = 0; i < _frames.Count; i++)
            {
                if (_frames[i].Normal != null) _frames[i].Normal.Dispose();
                if (_frames[i].Flipped != null) _frames[i].Flipped.Dispose();
            }
            _frames.Clear();
            _frameIndex = 0;
            _frameTimerMs = 0;
        }

        private Bitmap TrimTransparentBorders(Bitmap src)
        {
            int w = src.Width;
            int h = src.Height;
            int minX = w, minY = h, maxX = -1, maxY = -1;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (src.GetPixel(x, y).A > 10)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }

            if (maxX < minX || maxY < minY)
            {
                return (Bitmap)src.Clone();
            }

            int cropW = maxX - minX + 1;
            int cropH = maxY - minY + 1;
            Bitmap cropped = new Bitmap(cropW, cropH, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(cropped))
            {
                g.Clear(Color.Transparent);
                g.DrawImage(src, new Rectangle(0, 0, cropW, cropH), new Rectangle(minX, minY, cropW, cropH), GraphicsUnit.Pixel);
            }
            return cropped;
        }

        private string GetSpritePathForStyle(SpriteStyle style, int id, bool shiny)
        {
            string suffix = shiny ? "_shiny" : "";
            switch (style)
            {
                case SpriteStyle.Hgss:
                    return Path.Combine(Path.Combine(_spritesDir, "hgss"), id + suffix + ".png");
                case SpriteStyle.GbaFireRed:
                    return Path.Combine(Path.Combine(_spritesDir, "gba"), id + suffix + ".png");
                case SpriteStyle.GbaEmerald:
                    return Path.Combine(Path.Combine(_spritesDir, "emerald"), id + suffix + ".png");
                case SpriteStyle.GbcCrystal:
                    return Path.Combine(Path.Combine(_spritesDir, "gbc"), id + suffix + ".png");
                default:
                    return Path.Combine(_spritesDir, id + suffix + ".gif");
            }
        }

        private string GetResourceNameForStyle(SpriteStyle style, int id, bool shiny)
        {
            string suffix = shiny ? "_shiny" : "";
            switch (style)
            {
                case SpriteStyle.Hgss:
                    return "hgss_" + id + suffix + ".png";
                case SpriteStyle.GbaFireRed:
                    return "gba_" + id + suffix + ".png";
                case SpriteStyle.GbaEmerald:
                    return "emerald_" + id + suffix + ".png";
                case SpriteStyle.GbcCrystal:
                    return "gbc_" + id + suffix + ".png";
                default:
                    return "bw_" + id + suffix + ".gif";
            }
        }

        private void DecodeImageIntoFrames(Image img, bool isGif)
        {
            if (isGif)
            {
                FrameDimension dim = new FrameDimension(img.FrameDimensionsList[0]);
                int frameCount = img.GetFrameCount(dim);
                byte[] delayBytes = null;
                try
                {
                    PropertyItem prop = img.GetPropertyItem(0x5100);
                    delayBytes = prop.Value;
                }
                catch
                {
                }

                for (int i = 0; i < frameCount; i++)
                {
                    img.SelectActiveFrame(dim, i);
                    Bitmap normal = new Bitmap(img.Width, img.Height, PixelFormat.Format32bppArgb);
                    using (Graphics g = Graphics.FromImage(normal))
                    {
                        g.Clear(Color.Transparent);
                        g.DrawImage(img, 0, 0, img.Width, img.Height);
                    }

                    Bitmap flipped = (Bitmap)normal.Clone();
                    flipped.RotateFlip(RotateFlipType.RotateNoneFlipX);

                    int delayMs = 80;
                    if (delayBytes != null && i * 4 + 3 < delayBytes.Length)
                    {
                        int cs = BitConverter.ToInt32(delayBytes, i * 4);
                        delayMs = cs * 10;
                        if (delayMs < 35) delayMs = 65;
                    }

                    SpriteFrame sf = new SpriteFrame();
                    sf.Normal = normal;
                    sf.Flipped = flipped;
                    sf.DelayMs = delayMs;
                    _frames.Add(sf);
                }
            }
            else
            {
                using (Bitmap raw = new Bitmap(img.Width, img.Height, PixelFormat.Format32bppArgb))
                {
                    using (Graphics g = Graphics.FromImage(raw))
                    {
                        g.Clear(Color.Transparent);
                        g.DrawImage(img, 0, 0, img.Width, img.Height);
                    }
                    Bitmap normal = TrimTransparentBorders(raw);
                    Bitmap flipped = (Bitmap)normal.Clone();
                    flipped.RotateFlip(RotateFlipType.RotateNoneFlipX);

                    SpriteFrame sf = new SpriteFrame();
                    sf.Normal = normal;
                    sf.Flipped = flipped;
                    sf.DelayMs = 100;
                    _frames.Add(sf);
                }
            }
        }

        private bool TryLoadEmbeddedResource(string resName)
        {
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream s = asm.GetManifestResourceStream(resName))
                {
                    if (s == null) return false;
                    using (Image img = Image.FromStream(s))
                    {
                        bool isGif = resName.EndsWith(".gif", StringComparison.OrdinalIgnoreCase);
                        DecodeImageIntoFrames(img, isGif);
                    }
                }
                return _frames.Count > 0;
            }
            catch
            {
                return false;
            }
        }

        private void LoadSpriteFrames()
        {
            DisposeFrames();

            // 1. Load directly from embedded resources inside PokePet.exe (100% self-contained)
            string[] candidates = new string[]
            {
                GetResourceNameForStyle(_state.Style, _currentSpecies.Id, _state.IsShiny),
                GetResourceNameForStyle(_state.Style, _currentSpecies.Id, false),
                GetResourceNameForStyle(SpriteStyle.Hgss, _currentSpecies.Id, _state.IsShiny),
                GetResourceNameForStyle(SpriteStyle.Hgss, _currentSpecies.Id, false),
                "hgss_25.png"
            };

            for (int i = 0; i < candidates.Length; i++)
            {
                if (TryLoadEmbeddedResource(candidates[i]))
                {
                    return;
                }
            }

            // 2. Fallback to disk sprites folder if present
            string fullPath = GetSpritePathForStyle(_state.Style, _currentSpecies.Id, _state.IsShiny);
            if (!File.Exists(fullPath))
            {
                fullPath = GetSpritePathForStyle(_state.Style, _currentSpecies.Id, false);
            }
            if (File.Exists(fullPath))
            {
                try
                {
                    using (Image img = Image.FromFile(fullPath))
                    {
                        bool isGif = fullPath.EndsWith(".gif", StringComparison.OrdinalIgnoreCase);
                        DecodeImageIntoFrames(img, isGif);
                    }
                }
                catch
                {
                }
            }
        }

        private Icon CreatePokeballIcon()
        {
            Bitmap bmp = new Bitmap(32, 32, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                using (SolidBrush red = new SolidBrush(Color.FromArgb(232, 56, 56)))
                    g.FillPie(red, 2, 2, 28, 28, 180, 180);
                using (SolidBrush white = new SolidBrush(Color.White))
                    g.FillPie(white, 2, 2, 28, 28, 0, 180);
                using (Pen dark = new Pen(Color.FromArgb(35, 35, 40), 2.5f))
                {
                    g.DrawEllipse(dark, 2, 2, 28, 28);
                    g.DrawLine(dark, 2, 16, 30, 16);
                }
                using (SolidBrush darkFill = new SolidBrush(Color.FromArgb(35, 35, 40)))
                    g.FillEllipse(darkFill, 11, 11, 10, 10);
                using (SolidBrush innerWhite = new SolidBrush(Color.White))
                    g.FillEllipse(innerWhite, 13, 13, 6, 6);
            }
            IntPtr hIcon = bmp.GetHicon();
            Icon ico = (Icon)Icon.FromHandle(hIcon).Clone();
            DestroyIcon(hIcon);
            bmp.Dispose();
            return ico;
        }

        private void BuildMenu()
        {
            _menu = new ContextMenuStrip();
            _menu.Opening += delegate { UpdateMenuChecks(); };

            _miHeader = new ToolStripMenuItem("Pikachu • Nv. 1");
            _miHeader.Enabled = false;
            _miHeader.Font = new Font(_menu.Font, FontStyle.Bold);
            _menu.Items.Add(_miHeader);

            _miStats = new ToolStripMenuItem("♥ 85%  •  🍓 85%  •  ⚡ 90%");
            _miStats.Enabled = false;
            _menu.Items.Add(_miStats);
            _menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem miPet = new ToolStripMenuItem("Fazer carinho");
            miPet.Click += delegate { DoPet(); };
            _menu.Items.Add(miPet);

            ToolStripMenuItem miFeed = new ToolStripMenuItem("Dar Berry (Alimentar)");
            miFeed.Click += delegate { DoFeed(); };
            _menu.Items.Add(miFeed);

            ToolStripMenuItem miPlay = new ToolStripMenuItem("Usar golpe / Brincar");
            miPlay.Click += delegate { DoSpecialMove(); };
            _menu.Items.Add(miPlay);

            _miSleep = new ToolStripMenuItem("Cochilar");
            _miSleep.Click += delegate { ToggleSleep(); };
            _menu.Items.Add(_miSleep);

            _menu.Items.Add(new ToolStripSeparator());

            // Pokemon switcher
            ToolStripMenuItem miSwitch = new ToolStripMenuItem("Trocar Pokémon");
            for (int i = 0; i < _speciesList.Count; i++)
            {
                PokemonSpecies sp = _speciesList[i];
                ToolStripMenuItem item = new ToolStripMenuItem(sp.Name);
                int capturedId = sp.Id;
                item.Click += delegate { SelectPokemon(capturedId, true); };
                _speciesMenuItems[sp.Id] = item;
                miSwitch.DropDownItems.Add(item);
            }
            _menu.Items.Add(miSwitch);

            _miShiny = new ToolStripMenuItem("Modo Shiny (Raro)");
            _miShiny.Click += delegate
            {
                _state.IsShiny = !_state.IsShiny;
                LoadSpriteFrames();
                UpdateMenuChecks();
                ShowSpeech(_state.IsShiny ? "Uau! Modo Shiny ativado!" : "De volta às cores clássicas!", 3.2f);
                SpawnParticles(ParticleKind.Star, 10, Color.Gold);
                if (_state.SoundEnabled) SoundSynth.PlayLevelUp();
                SaveState();
            };
            _menu.Items.Add(_miShiny);

            // Sprite style switcher
            ToolStripMenuItem miStyle = new ToolStripMenuItem("Estilo dos Sprites (Game Boy)");
            _miStyleHgss = new ToolStripMenuItem("Pixel Detalhado (HeartGold / DS)");
            _miStyleHgss.Click += delegate { SetStyle(SpriteStyle.Hgss, "Visual Pixel Detalhado ativado!"); };
            _miStyleGbaFr = new ToolStripMenuItem("Game Boy Advance (FireRed)");
            _miStyleGbaFr.Click += delegate { SetStyle(SpriteStyle.GbaFireRed, "Estilo GBA FireRed ativado!"); };
            _miStyleGbaEm = new ToolStripMenuItem("Game Boy Advance (Emerald)");
            _miStyleGbaEm.Click += delegate { SetStyle(SpriteStyle.GbaEmerald, "Estilo GBA Emerald ativado!"); };
            _miStyleGbc = new ToolStripMenuItem("Game Boy Color (Crystal)");
            _miStyleGbc.Click += delegate { SetStyle(SpriteStyle.GbcCrystal, "Estilo retrô Game Boy Color!"); };
            _miStyleBw = new ToolStripMenuItem("Animado (Black & White)");
            _miStyleBw.Click += delegate { SetStyle(SpriteStyle.BwAnimated, "Sprites animados Gen 5!"); };
            miStyle.DropDownItems.Add(_miStyleHgss);
            miStyle.DropDownItems.Add(_miStyleGbaFr);
            miStyle.DropDownItems.Add(_miStyleGbaEm);
            miStyle.DropDownItems.Add(_miStyleGbc);
            miStyle.DropDownItems.Add(_miStyleBw);
            _menu.Items.Add(miStyle);

            // Behavior
            ToolStripMenuItem miBeh = new ToolStripMenuItem("Comportamento");
            _miBehCorner = new ToolStripMenuItem("Ficar no cantinho");
            _miBehCorner.Click += delegate { SetBehavior(BehaviorMode.Corner); };
            _miBehRoam = new ToolStripMenuItem("Passear na barra de tarefas");
            _miBehRoam.Click += delegate { SetBehavior(BehaviorMode.Roam); };
            _miBehPinned = new ToolStripMenuItem("Posição fixa (onde eu soltar)");
            _miBehPinned.Click += delegate { SetBehavior(BehaviorMode.Pinned); };
            miBeh.DropDownItems.Add(_miBehCorner);
            miBeh.DropDownItems.Add(_miBehRoam);
            miBeh.DropDownItems.Add(_miBehPinned);
            _menu.Items.Add(miBeh);

            // Size
            ToolStripMenuItem miSize = new ToolStripMenuItem("Tamanho");
            _miSizeSmall = new ToolStripMenuItem("Pequeno (1.5x)");
            _miSizeSmall.Click += delegate { SetScale(1.5f); };
            _miSizeMed = new ToolStripMenuItem("Médio (2x)");
            _miSizeMed.Click += delegate { SetScale(2.0f); };
            _miSizeLarge = new ToolStripMenuItem("Grande (3x)");
            _miSizeLarge.Click += delegate { SetScale(3.0f); };
            miSize.DropDownItems.Add(_miSizeSmall);
            miSize.DropDownItems.Add(_miSizeMed);
            miSize.DropDownItems.Add(_miSizeLarge);
            _menu.Items.Add(miSize);

            _menu.Items.Add(new ToolStripSeparator());

            _miAutoChat = new ToolStripMenuItem("Falas espontâneas");
            _miAutoChat.Click += delegate
            {
                _state.AutoChatEnabled = !_state.AutoChatEnabled;
                UpdateMenuChecks();
                SaveState();
            };
            _menu.Items.Add(_miAutoChat);

            _miSound = new ToolStripMenuItem("Efeitos sonoros");
            _miSound.Click += delegate
            {
                _state.SoundEnabled = !_state.SoundEnabled;
                UpdateMenuChecks();
                if (_state.SoundEnabled) SoundSynth.PlayPet();
                SaveState();
            };
            _menu.Items.Add(_miSound);

            _miTopMost = new ToolStripMenuItem("Sempre sobre outras janelas");
            _miTopMost.Click += delegate
            {
                _state.TopMost = !_state.TopMost;
                this.TopMost = _state.TopMost;
                UpdateMenuChecks();
                SaveState();
            };
            _menu.Items.Add(_miTopMost);

            _miStartup = new ToolStripMenuItem("Iniciar com o Windows");
            _miStartup.Click += delegate
            {
                ToggleStartup();
                UpdateMenuChecks();
            };
            _menu.Items.Add(_miStartup);

            ToolStripMenuItem miResetCorner = new ToolStripMenuItem("Voltar pro cantinho");
            miResetCorner.Click += delegate
            {
                _isHiddenByUser = false;
                this.Show();
                SnapToCorner();
            };
            _menu.Items.Add(miResetCorner);

            _menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem miHideShow = new ToolStripMenuItem("Esconder / Mostrar");
            miHideShow.Click += delegate
            {
                if (this.Visible)
                {
                    _isHiddenByUser = true;
                    this.Hide();
                }
                else
                {
                    _isHiddenByUser = false;
                    this.Show();
                    ShowSpeech("Voltei!", 2.5f);
                }
            };
            _menu.Items.Add(miHideShow);

            ToolStripMenuItem miExit = new ToolStripMenuItem("Sair");
            miExit.Click += delegate
            {
                SaveState();
                Application.Exit();
            };
            _menu.Items.Add(miExit);
        }

        private void BuildTrayIcon()
        {
            _trayIcon = new NotifyIcon();
            _trayIcon.Icon = CreatePokeballIcon();
            _trayIcon.Text = "PokePet - Seu Pokémon no cantinho";
            _trayIcon.ContextMenuStrip = _menu;
            _trayIcon.Visible = true;
            _trayIcon.DoubleClick += delegate
            {
                _isHiddenByUser = false;
                this.Show();
                this.TopMost = _state.TopMost;
                DoPet();
            };
        }

        private void UpdateMenuChecks()
        {
            if (_currentSpecies == null) return;
            int xpNeeded = XpForNextLevel(_state.Level);
            _miHeader.Text = _currentSpecies.Name + (_state.IsShiny ? " ★" : "") + "  •  Nv. " + _state.Level + " (" + _state.Xp + "/" + xpNeeded + " XP)";
            _miStats.Text = "Felicidade " + _state.Happiness + "%  •  Fome " + _state.Fullness + "%  •  Energia " + _state.Energy + "%";
            _miSleep.Text = _isSleeping ? "Acordar" : "Cochilar";
            _miShiny.Checked = _state.IsShiny;
            _miSound.Checked = _state.SoundEnabled;
            _miAutoChat.Checked = _state.AutoChatEnabled;
            _miTopMost.Checked = _state.TopMost;
            _miStartup.Checked = IsStartupEnabled();

            _miBehCorner.Checked = (_state.Behavior == BehaviorMode.Corner);
            _miBehRoam.Checked = (_state.Behavior == BehaviorMode.Roam);
            _miBehPinned.Checked = (_state.Behavior == BehaviorMode.Pinned);

            _miSizeSmall.Checked = (Math.Abs(_state.Scale - 1.5f) < 0.1f);
            _miSizeMed.Checked = (Math.Abs(_state.Scale - 2.0f) < 0.1f);
            _miSizeLarge.Checked = (Math.Abs(_state.Scale - 3.0f) < 0.1f);

            _miStyleHgss.Checked = (_state.Style == SpriteStyle.Hgss);
            _miStyleGbaFr.Checked = (_state.Style == SpriteStyle.GbaFireRed);
            _miStyleGbaEm.Checked = (_state.Style == SpriteStyle.GbaEmerald);
            _miStyleGbc.Checked = (_state.Style == SpriteStyle.GbcCrystal);
            _miStyleBw.Checked = (_state.Style == SpriteStyle.BwAnimated);

            foreach (KeyValuePair<int, ToolStripMenuItem> kv in _speciesMenuItems)
            {
                kv.Value.Checked = (kv.Key == _currentSpecies.Id);
            }

            if (_trayIcon != null)
            {
                _trayIcon.Text = "PokePet: " + _currentSpecies.Name + " (Nv. " + _state.Level + ")";
            }
        }

        private void SetBehavior(BehaviorMode mode)
        {
            _state.Behavior = mode;
            _walkDir = 0;
            if (mode == BehaviorMode.Corner)
            {
                Rectangle wa = GetCurrentWorkArea();
                float minX = wa.Left + 55f - (CanvasWidth / 2f);
                float maxX = wa.Right - 55f - (CanvasWidth / 2f);
                _cornerAnchorX = Clamp(_posX, minX, maxX);
                ShowSpeech("Beleza! Vou ficar por aqui no cantinho.", 3.0f);
            }
            else if (mode == BehaviorMode.Roam)
            {
                ShowSpeech("Eba! Hora de passear pela tela!", 3.0f);
            }
            else
            {
                ShowSpeech("Combinado! Fico paradinho aqui.", 3.0f);
            }
            UpdateMenuChecks();
            SaveState();
        }

        private void SetScale(float scale)
        {
            _state.Scale = scale;
            UpdateMenuChecks();
            SaveState();
        }

        private void SetStyle(SpriteStyle style, string msg)
        {
            _state.Style = style;
            LoadSpriteFrames();
            UpdateMenuChecks();
            _hopVy = -5.5f;
            ShowSpeech(msg, 3.0f);
            SpawnParticles(ParticleKind.Star, 6, _currentSpecies.AccentColor);
            if (_state.SoundEnabled) SoundSynth.PlayPet();
            SaveState();
        }

        private int XpForNextLevel(int lvl)
        {
            return 40 + (lvl - 1) * 25;
        }

        private void AddXp(int amount)
        {
            _state.Xp += amount;
            int needed = XpForNextLevel(_state.Level);
            if (_state.Xp >= needed)
            {
                _state.Xp -= needed;
                _state.Level++;
                _state.Happiness = 100;
                _state.Energy = Math.Min(100, _state.Energy + 20);
                _hopVy = -8.5f;
                ShowSpeech("SUBIU DE NÍVEL! Agora Nv. " + _state.Level + "!", 4.5f);
                SpawnParticles(ParticleKind.Star, 14, Color.Gold);
                if (_state.SoundEnabled) SoundSynth.PlayLevelUp();
            }
            SaveState();
        }

        private void DoPet()
        {
            _lastInteraction = DateTime.Now;
            if (_isSleeping)
            {
                _isSleeping = false;
                ShowSpeech("Bocejo... oi! Que bom te ver!", 3.2f);
            }
            else
            {
                string line = _currentSpecies.PetLines[_rng.Next(_currentSpecies.PetLines.Length)];
                ShowSpeech(line, 3.2f);
            }

            _state.Happiness = Math.Min(100, _state.Happiness + 12);
            _hopVy = -6.0f;
            _squash = 0.82f;
            SpawnParticles(ParticleKind.Heart, 6, Color.FromArgb(255, 85, 125));
            if (_state.SoundEnabled) SoundSynth.PlayPet();
            AddXp(10);
        }

        private void DoFeed()
        {
            _lastInteraction = DateTime.Now;
            _isSleeping = false;
            _berryTimer = 1.1f;
            _berryY = -55f;
            _state.Fullness = Math.Min(100, _state.Fullness + 30);
            _state.Happiness = Math.Min(100, _state.Happiness + 10);
            _state.Energy = Math.Min(100, _state.Energy + 12);
            _hopVy = -5.5f;
            ShowSpeech("Nhac nhac! Berry deliciosa!", 3.5f);
            SpawnParticles(ParticleKind.Berry, 4, Color.FromArgb(235, 70, 120));
            SpawnParticles(ParticleKind.Heart, 3, Color.FromArgb(255, 95, 130));
            if (_state.SoundEnabled) SoundSynth.PlayEat();
            AddXp(12);
        }

        private void DoSpecialMove()
        {
            _lastInteraction = DateTime.Now;
            _isSleeping = false;
            _state.Happiness = Math.Min(100, _state.Happiness + 15);
            _state.Energy = Math.Max(10, _state.Energy - 6);
            _hopVy = -8.2f;
            _squash = 0.78f;
            string line = _currentSpecies.SpecialLines[_rng.Next(_currentSpecies.SpecialLines.Length)];
            ShowSpeech(line, 3.6f);
            SpawnParticles(_currentSpecies.SpecialParticle, 12, _currentSpecies.AccentColor);
            if (_state.SoundEnabled) SoundSynth.PlaySpecial();
            AddXp(16);
        }

        private void ToggleSleep()
        {
            _lastInteraction = DateTime.Now;
            _isSleeping = !_isSleeping;
            _walkDir = 0;
            if (_isSleeping)
            {
                ShowSpeech("Hora de tirar um cochilo... Zzz", 3.0f);
                if (_state.SoundEnabled) SoundSynth.PlaySleep();
            }
            else
            {
                _hopVy = -5.0f;
                ShowSpeech("Acordei renovado!", 3.0f);
                if (_state.SoundEnabled) SoundSynth.PlayPet();
            }
            UpdateMenuChecks();
        }

        private void ShowSpeech(string text, float durationSec)
        {
            _speechText = text;
            _speechTimerSec = durationSec;
        }

        private void SpawnParticles(ParticleKind kind, int count, Color color)
        {
            float cx = CanvasWidth / 2f;
            float cy = CanvasHeight - GroundOffsetBottom - GetSpriteDisplayHeight() * 0.65f;
            for (int i = 0; i < count; i++)
            {
                Particle p = new Particle();
                p.Kind = kind;
                p.X = cx + (float)(_rng.NextDouble() * 54 - 27);
                p.Y = cy + (float)(_rng.NextDouble() * 24 - 12);
                p.Vx = (float)(_rng.NextDouble() * 44 - 22);
                p.Vy = -(float)(26 + _rng.NextDouble() * 42);
                p.MaxLife = 0.9f + (float)_rng.NextDouble() * 0.8f;
                p.Life = p.MaxLife;
                p.Size = 7f + (float)_rng.NextDouble() * 6f;
                p.Color = color;
                p.Phase = (float)(_rng.NextDouble() * Math.PI * 2);
                _particles.Add(p);
            }
        }

        private float GetSpriteDisplayHeight()
        {
            if (_frames.Count == 0) return 80f;
            return _frames[0].Normal.Height * _state.Scale;
        }

        private float GetSpriteDisplayWidth()
        {
            if (_frames.Count == 0) return 80f;
            return _frames[0].Normal.Width * _state.Scale;
        }

        private void OnPetMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right)
            {
                SetForegroundWindow(this.Handle);
                _menu.Show(Cursor.Position);
                return;
            }
            if (e.Button == MouseButtons.Left)
            {
                _isDragging = true;
                _dragMoved = false;
                _dragStartMouse = Cursor.Position;
                _dragStartForm = this.Location;
                _velY = 0;
                _walkDir = 0;
            }
        }

        private void OnPetMouseMove(object sender, MouseEventArgs e)
        {
            if (_isDragging)
            {
                Point cur = Cursor.Position;
                int dx = cur.X - _dragStartMouse.X;
                int dy = cur.Y - _dragStartMouse.Y;
                if (Math.Abs(dx) > 5 || Math.Abs(dy) > 5)
                {
                    if (!_dragMoved)
                    {
                        _dragMoved = true;
                        _isSleeping = false;
                        ShowSpeech(_rng.Next(2) == 0 ? "Eita! Tô voando!" : "Me seguraaa!", 2.5f);
                    }
                    _posX = _dragStartForm.X + dx;
                    _posY = _dragStartForm.Y + dy;
                    if (dx > 2) _facingRight = true;
                    else if (dx < -2) _facingRight = false;
                    this.Location = new Point((int)_posX, (int)_posY);
                }
            }
        }

        private void OnPetMouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && _isDragging)
            {
                _isDragging = false;
                if (!_dragMoved)
                {
                    DateTime now = DateTime.Now;
                    if ((now - _lastClickTime).TotalMilliseconds <= 340)
                    {
                        _lastClickTime = DateTime.MinValue;
                        DoSpecialMove();
                    }
                    else
                    {
                        _lastClickTime = now;
                        DoPet();
                    }
                }
                else
                {
                    if (_state.Behavior == BehaviorMode.Corner)
                    {
                        Rectangle wa = GetCurrentWorkArea();
                        float minX = wa.Left + 55f - (CanvasWidth / 2f);
                        float maxX = wa.Right - 55f - (CanvasWidth / 2f);
                        _cornerAnchorX = Clamp(_posX, minX, maxX);
                    }
                    SaveState();
                }
            }
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (_isHiddenByUser) return;

            DateTime now = DateTime.Now;
            float dt = (float)(now - _lastTickTime).TotalSeconds;
            _lastTickTime = now;
            if (dt <= 0 || dt > 0.25f) dt = 0.033f;
            _animClock += dt;

            // Advance GIF frame
            if (_frames.Count > 1)
            {
                float animSpeed = _isSleeping ? 0.35f : (_isDragging ? 1.4f : 1.0f);
                _frameTimerMs += dt * 1000.0 * animSpeed;
                int curDelay = _frames[_frameIndex].DelayMs;
                if (_frameTimerMs >= curDelay)
                {
                    _frameTimerMs -= curDelay;
                    _frameIndex = (_frameIndex + 1) % _frames.Count;
                }
            }

            // Update squash recovery
            _squash += (1.0f - _squash) * Math.Min(1.0f, dt * 10f);

            // Hop bounce physics
            if (_hopY < 0 || _hopVy < 0)
            {
                _hopVy += 26f * dt;
                _hopY += _hopVy * dt * 60f * 0.16f;
                if (_hopY >= 0)
                {
                    _hopY = 0;
                    _hopVy = 0;
                    _squash = 0.86f;
                }
            }

            // Berry animation
            if (_berryTimer > 0)
            {
                _berryTimer -= dt;
                _berryY += 55f * dt;
                if (_berryY > 0) _berryY = 0;
            }

            // Speech countdown
            if (_speechTimerSec > 0)
            {
                _speechTimerSec -= dt;
                if (_speechTimerSec <= 0) _speechText = "";
            }

            // Gravity & movement
            Rectangle wa = GetCurrentWorkArea();
            float groundY = wa.Bottom - CanvasHeight + GroundOffsetBottom;

            if (!_isDragging)
            {
                if (_state.Behavior != BehaviorMode.Pinned)
                {
                    if (_posY < groundY - 0.5f)
                    {
                        _velY += 1100f * dt;
                        _posY += _velY * dt;
                        if (_posY >= groundY)
                        {
                            _posY = groundY;
                            _velY = 0;
                            _squash = 0.80f;
                        }
                    }
                    else
                    {
                        _posY = groundY;
                        _velY = 0;
                        UpdateAutonomousBehavior(dt, wa);
                    }
                }
                else
                {
                    // Clamp inside screen even when pinned
                    float minX = wa.Left + 55f - (CanvasWidth / 2f);
                    float maxX = wa.Right - 55f - (CanvasWidth / 2f);
                    _posX = Clamp(_posX, minX, maxX);
                    _posY = Clamp(_posY, wa.Top - 80, groundY);
                }

                this.Location = new Point((int)Math.Round(_posX), (int)Math.Round(_posY));
            }

            // Periodic sleep Zzz particles
            if (_isSleeping)
            {
                _zzzCooldown -= dt;
                if (_zzzCooldown <= 0)
                {
                    _zzzCooldown = 1.4f;
                    Particle z = new Particle();
                    z.Kind = ParticleKind.Zzz;
                    z.X = CanvasWidth / 2f + 16;
                    z.Y = CanvasHeight - GroundOffsetBottom - GetSpriteDisplayHeight() - 2;
                    z.Vx = 10f;
                    z.Vy = -22f;
                    z.MaxLife = 1.8f;
                    z.Life = z.MaxLife;
                    z.Size = 11f;
                    z.Color = Color.FromArgb(145, 195, 255);
                    _particles.Add(z);
                }
            }

            // Update particles
            for (int i = _particles.Count - 1; i >= 0; i--)
            {
                Particle p = _particles[i];
                p.Life -= dt;
                if (p.Life <= 0)
                {
                    _particles.RemoveAt(i);
                    continue;
                }
                p.X += p.Vx * dt;
                p.Y += p.Vy * dt;
                if (p.Kind == ParticleKind.Bubble || p.Kind == ParticleKind.Leaf || p.Kind == ParticleKind.Zzz)
                {
                    p.X += (float)Math.Sin((p.MaxLife - p.Life) * 5.0 + p.Phase) * 14f * dt;
                }
                else if (p.Kind == ParticleKind.Berry)
                {
                    p.Vy += 160f * dt;
                }
            }

            // Gentle stat tick every 60s
            if ((now - _lastStatTick).TotalSeconds >= 60)
            {
                _lastStatTick = now;
                if (_isSleeping)
                {
                    _state.Energy = Math.Min(100, _state.Energy + 6);
                    if (_state.Energy >= 100 && _rng.Next(4) == 0)
                    {
                        _isSleeping = false;
                        ShowSpeech("Dormi super bem! Tô pronto!", 3.5f);
                    }
                }
                else
                {
                    if (_rng.Next(2) == 0) _state.Fullness = Math.Max(15, _state.Fullness - 1);
                    if (_rng.Next(3) == 0) _state.Energy = Math.Max(20, _state.Energy - 1);
                    if (_rng.Next(3) == 0) _state.Happiness = Math.Max(30, _state.Happiness - 1);

                    // Auto nap if idle for 4+ minutes or low energy
                    if ((now - _lastInteraction).TotalMinutes >= 4.5 && _state.Energy <= 70 && _rng.Next(4) == 0)
                    {
                        _isSleeping = true;
                        _walkDir = 0;
                    }
                }
                SaveState();
            }

            // Periodic friendly auto-chat every ~5 minutes
            if (_state.AutoChatEnabled && !_isSleeping && !_isDragging && string.IsNullOrEmpty(_speechText))
            {
                if ((now - _lastAutoChat).TotalSeconds >= 260)
                {
                    _lastAutoChat = now;
                    if (_state.Fullness <= 35)
                    {
                        ShowSpeech("Tô com um pouquinho de fome... (clique direito)", 4.5f);
                    }
                    else
                    {
                        string msg = _currentSpecies.IdleLines[_rng.Next(_currentSpecies.IdleLines.Length)];
                        ShowSpeech(msg, 4.5f);
                    }
                }
            }

            RenderFrame();
        }

        private void UpdateAutonomousBehavior(float dt, Rectangle wa)
        {
            if (_isSleeping) return;

            float screenMinX = wa.Left + 55f - (CanvasWidth / 2f);
            float screenMaxX = wa.Right - 55f - (CanvasWidth / 2f);
            float minX, maxX;
            if (_state.Behavior == BehaviorMode.Corner)
            {
                minX = Math.Max(screenMinX, _cornerAnchorX - 45f);
                maxX = Math.Min(screenMaxX, _cornerAnchorX + 25f);
            }
            else
            {
                minX = screenMinX;
                maxX = screenMaxX;
            }

            if (_walkTimerSec > 0)
            {
                _walkTimerSec -= dt;
                float speed = (_state.Behavior == BehaviorMode.Corner) ? 28f : 44f;
                _posX += _walkDir * speed * dt;
                if (_posX <= minX)
                {
                    _posX = minX;
                    _walkDir = 1;
                    _facingRight = true;
                }
                else if (_posX >= maxX)
                {
                    _posX = maxX;
                    _walkDir = -1;
                    _facingRight = false;
                }
                if (_walkTimerSec <= 0)
                {
                    _walkDir = 0;
                    _idleTimerSec = 4.0f + (float)_rng.NextDouble() * 7.0f;
                }
            }
            else
            {
                _idleTimerSec -= dt;
                if (_idleTimerSec <= 0)
                {
                    int roll = _rng.Next(100);
                    if (roll < 55)
                    {
                        // Take a gentle walk
                        _walkDir = _rng.Next(2) == 0 ? -1 : 1;
                        _facingRight = (_walkDir > 0);
                        _walkTimerSec = (_state.Behavior == BehaviorMode.Corner)
                            ? (1.0f + (float)_rng.NextDouble() * 1.5f)
                            : (2.5f + (float)_rng.NextDouble() * 4.0f);
                    }
                    else if (roll < 78)
                    {
                        // Just look the other way
                        _facingRight = !_facingRight;
                        _idleTimerSec = 3.5f + (float)_rng.NextDouble() * 5.0f;
                    }
                    else
                    {
                        // Little happy idle hop
                        _hopVy = -4.2f;
                        _idleTimerSec = 4.5f + (float)_rng.NextDouble() * 5.0f;
                    }
                }
            }
        }

        private void RenderFrame()
        {
            using (Graphics g = Graphics.FromImage(_canvas))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

                if (_frames.Count > 0)
                {
                    SpriteFrame sf = _frames[_frameIndex];
                    Bitmap sprite = _facingRight ? sf.Flipped : sf.Normal;

                    float drawW = sprite.Width * _state.Scale;
                    float drawH = sprite.Height * _state.Scale;

                    // Subtle retro handheld breathing & walking bob for single-frame Game Boy / HGSS sprites
                    float liveSquash = _squash;
                    float liveBobY = 0f;
                    if (_frames.Count == 1)
                    {
                        if (_isSleeping)
                        {
                            liveSquash *= (0.94f + (float)Math.Sin(_animClock * 2.0) * 0.025f);
                        }
                        else if (_walkDir != 0)
                        {
                            liveBobY = -Math.Abs((float)Math.Sin(_animClock * 9.5)) * 7f;
                            liveSquash *= (1.0f + (float)Math.Sin(_animClock * 9.5) * 0.035f);
                        }
                        else if (!_isDragging)
                        {
                            liveSquash *= (1.0f + (float)Math.Sin(_animClock * 3.0) * 0.022f);
                        }
                    }

                    // Squash & stretch
                    float scaledH = drawH * liveSquash;
                    float scaledW = drawW * (2.0f - liveSquash);

                    float spriteX = (CanvasWidth - scaledW) / 2f;
                    float groundLineY = CanvasHeight - GroundOffsetBottom;
                    float spriteY = groundLineY - scaledH + _hopY + liveBobY;

                    // Subtle soft ground shadow
                    if (!_isDragging)
                    {
                        float shadowFactor = Clamp(1.0f + _hopY / 60f, 0.45f, 1.0f);
                        float shadowW = Math.Max(28f, drawW * 0.62f * shadowFactor);
                        float shadowH = Math.Max(7f, 10f * shadowFactor);
                        float shadowX = (CanvasWidth - shadowW) / 2f;
                        float shadowY = groundLineY - shadowH * 0.55f;
                        using (SolidBrush shadowBrush = new SolidBrush(Color.FromArgb((int)(70 * shadowFactor), 15, 20, 35)))
                        {
                            g.FillEllipse(shadowBrush, shadowX, shadowY, shadowW, shadowH);
                        }
                    }

                    // Crisp pixel art draw
                    InterpolationMode prevInterp = g.InterpolationMode;
                    PixelOffsetMode prevOffset = g.PixelOffsetMode;
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = PixelOffsetMode.Half;

                    // Slight dimmed tint when sleeping
                    if (_isSleeping)
                    {
                        ColorMatrix cm = new ColorMatrix();
                        cm.Matrix00 = 0.88f;
                        cm.Matrix11 = 0.88f;
                        cm.Matrix22 = 0.96f;
                        cm.Matrix33 = 1.0f;
                        using (ImageAttributes ia = new ImageAttributes())
                        {
                            ia.SetColorMatrix(cm);
                            Rectangle dest = new Rectangle((int)Math.Round(spriteX), (int)Math.Round(spriteY), (int)Math.Round(scaledW), (int)Math.Round(scaledH));
                            g.DrawImage(sprite, dest, 0, 0, sprite.Width, sprite.Height, GraphicsUnit.Pixel, ia);
                        }
                    }
                    else
                    {
                        g.DrawImage(sprite, spriteX, spriteY, scaledW, scaledH);
                    }

                    g.InterpolationMode = prevInterp;
                    g.PixelOffsetMode = prevOffset;

                    // Draw Berry being eaten
                    if (_berryTimer > 0)
                    {
                        DrawBerry(g, CanvasWidth / 2f + (_facingRight ? 22 : -22), spriteY + scaledH * 0.55f + _berryY, 12f);
                    }

                    // Draw Particles
                    DrawParticles(g);

                    // Draw Speech Bubble or Hover Name Tag
                    float topAnchorY = Math.Min(spriteY - 8, groundLineY - drawH - 8);
                    if (!string.IsNullOrEmpty(_speechText))
                    {
                        DrawSpeechBubble(g, _speechText, CanvasWidth / 2f, topAnchorY);
                    }
                    else if (_isHovering && !_isDragging)
                    {
                        string tag = _currentSpecies.Name + "  Nv." + _state.Level + (_isSleeping ? " (Zzz)" : "");
                        DrawMiniTag(g, tag, CanvasWidth / 2f, topAnchorY);
                    }
                }
            }

            ApplyLayeredBitmap(_canvas);
        }

        private void DrawParticles(Graphics g)
        {
            for (int i = 0; i < _particles.Count; i++)
            {
                Particle p = _particles[i];
                float alphaFrac = Clamp(p.Life / p.MaxLife, 0f, 1f);
                int alpha = (int)(alphaFrac * 245);
                if (alpha <= 5) continue;

                Color c = Color.FromArgb(alpha, p.Color);
                float s = p.Size;

                switch (p.Kind)
                {
                    case ParticleKind.Heart:
                        DrawHeart(g, p.X, p.Y, s, c);
                        break;
                    case ParticleKind.Spark:
                        DrawLightning(g, p.X, p.Y, s, c);
                        break;
                    case ParticleKind.Flame:
                        using (SolidBrush outer = new SolidBrush(Color.FromArgb(alpha, 255, 110, 30)))
                        using (SolidBrush inner = new SolidBrush(Color.FromArgb(alpha, 255, 225, 80)))
                        {
                            g.FillEllipse(outer, p.X - s * 0.5f, p.Y - s * 0.6f, s, s * 1.25f);
                            g.FillEllipse(inner, p.X - s * 0.25f, p.Y - s * 0.2f, s * 0.5f, s * 0.65f);
                        }
                        break;
                    case ParticleKind.Bubble:
                        using (SolidBrush fill = new SolidBrush(Color.FromArgb(alpha / 3, 120, 215, 255)))
                        using (Pen rim = new Pen(Color.FromArgb(alpha, 160, 235, 255), 1.6f))
                        using (SolidBrush shine = new SolidBrush(Color.FromArgb(alpha, 255, 255, 255)))
                        {
                            g.FillEllipse(fill, p.X - s * 0.5f, p.Y - s * 0.5f, s, s);
                            g.DrawEllipse(rim, p.X - s * 0.5f, p.Y - s * 0.5f, s, s);
                            g.FillEllipse(shine, p.X - s * 0.22f, p.Y - s * 0.28f, s * 0.25f, s * 0.25f);
                        }
                        break;
                    case ParticleKind.Leaf:
                        using (SolidBrush leafBrush = new SolidBrush(Color.FromArgb(alpha, 85, 205, 95)))
                        using (Pen vein = new Pen(Color.FromArgb(alpha, 45, 130, 55), 1.2f))
                        {
                            g.FillEllipse(leafBrush, p.X - s * 0.6f, p.Y - s * 0.35f, s * 1.2f, s * 0.7f);
                            g.DrawLine(vein, p.X - s * 0.5f, p.Y, p.X + s * 0.5f, p.Y);
                        }
                        break;
                    case ParticleKind.Star:
                        DrawStar(g, p.X, p.Y, s * 0.65f, c);
                        break;
                    case ParticleKind.Note:
                        using (Font f = new Font("Segoe UI Symbol", s + 2, FontStyle.Bold))
                        using (SolidBrush b = new SolidBrush(c))
                        {
                            g.DrawString("♪", f, b, p.X - s * 0.5f, p.Y - s * 0.6f);
                        }
                        break;
                    case ParticleKind.Zzz:
                        using (Font f = new Font("Segoe UI", s, FontStyle.Bold))
                        using (SolidBrush shadow = new SolidBrush(Color.FromArgb(alpha / 2, 20, 30, 55)))
                        using (SolidBrush b = new SolidBrush(c))
                        {
                            g.DrawString("Z", f, shadow, p.X + 1, p.Y + 1);
                            g.DrawString("Z", f, b, p.X, p.Y);
                        }
                        break;
                    case ParticleKind.Berry:
                        DrawBerry(g, p.X, p.Y, s);
                        break;
                    case ParticleKind.Ghost:
                        using (SolidBrush orb = new SolidBrush(Color.FromArgb(alpha, 155, 85, 235)))
                        using (SolidBrush core = new SolidBrush(Color.FromArgb(alpha, 235, 190, 255)))
                        {
                            g.FillEllipse(orb, p.X - s * 0.5f, p.Y - s * 0.5f, s, s);
                            g.FillEllipse(core, p.X - s * 0.22f, p.Y - s * 0.22f, s * 0.44f, s * 0.44f);
                        }
                        break;
                }
            }
        }

        private void DrawHeart(Graphics g, float cx, float cy, float size, Color color)
        {
            float r = size * 0.28f;
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddArc(cx - 2 * r, cy - r, 2 * r, 2 * r, 180, 180);
                path.AddArc(cx, cy - r, 2 * r, 2 * r, 180, 180);
                path.AddLine(cx + 2 * r, cy, cx, cy + 2.1f * r);
                path.AddLine(cx, cy + 2.1f * r, cx - 2 * r, cy);
                path.CloseFigure();
                using (SolidBrush b = new SolidBrush(color))
                {
                    g.FillPath(b, path);
                }
            }
        }

        private void DrawLightning(Graphics g, float cx, float cy, float size, Color color)
        {
            PointF[] pts = new PointF[]
            {
                new PointF(cx + size * 0.1f, cy - size * 0.6f),
                new PointF(cx - size * 0.35f, cy + size * 0.05f),
                new PointF(cx + size * 0.02f, cy + size * 0.05f),
                new PointF(cx - size * 0.15f, cy + size * 0.65f),
                new PointF(cx + size * 0.38f, cy - size * 0.08f),
                new PointF(cx + size * 0.02f, cy - size * 0.08f)
            };
            using (SolidBrush b = new SolidBrush(color))
            {
                g.FillPolygon(b, pts);
            }
        }

        private void DrawStar(Graphics g, float cx, float cy, float radius, Color color)
        {
            PointF[] pts = new PointF[10];
            double angle = -Math.PI / 2.0;
            double step = Math.PI / 5.0;
            for (int i = 0; i < 10; i++)
            {
                float r = (i % 2 == 0) ? radius : radius * 0.44f;
                pts[i] = new PointF(cx + (float)(Math.Cos(angle) * r), cy + (float)(Math.Sin(angle) * r));
                angle += step;
            }
            using (SolidBrush b = new SolidBrush(color))
            {
                g.FillPolygon(b, pts);
            }
        }

        private void DrawBerry(Graphics g, float cx, float cy, float size)
        {
            using (SolidBrush berry = new SolidBrush(Color.FromArgb(235, 65, 110)))
            using (SolidBrush leaf = new SolidBrush(Color.FromArgb(75, 195, 95)))
            using (SolidBrush highlight = new SolidBrush(Color.FromArgb(190, 255, 220, 235)))
            {
                g.FillEllipse(berry, cx - size * 0.45f, cy - size * 0.4f, size * 0.9f, size * 0.9f);
                g.FillEllipse(leaf, cx - size * 0.25f, cy - size * 0.62f, size * 0.5f, size * 0.32f);
                g.FillEllipse(highlight, cx - size * 0.22f, cy - size * 0.22f, size * 0.22f, size * 0.22f);
            }
        }

        private void DrawSpeechBubble(Graphics g, string text, float centerX, float bottomY)
        {
            using (Font font = new Font("Segoe UI", 9.0f, FontStyle.Bold))
            {
                SizeF measured = g.MeasureString(text, font, CanvasWidth - 36);
                float padX = 12f;
                float padY = 7f;
                float w = Math.Min(CanvasWidth - 16, measured.Width + padX * 2);
                float h = measured.Height + padY * 2;
                float x = Clamp(centerX - w / 2f, 8, CanvasWidth - w - 8);
                float y = Math.Max(6, bottomY - h - 8);

                RectangleF rect = new RectangleF(x, y, w, h);
                using (GraphicsPath shadowPath = RoundedRect(new RectangleF(x + 2, y + 3, w, h), 11f))
                using (SolidBrush shadowBrush = new SolidBrush(Color.FromArgb(55, 15, 20, 35)))
                {
                    g.FillPath(shadowBrush, shadowPath);
                }

                using (GraphicsPath bubblePath = RoundedRect(rect, 11f))
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(245, 255, 255, 255)))
                using (Pen border = new Pen(Color.FromArgb(220, 60, 70, 95), 1.6f))
                {
                    g.FillPath(bg, bubblePath);
                    g.DrawPath(border, bubblePath);
                }

                // Small triangle pointer
                float tipX = Clamp(centerX, x + 14, x + w - 14);
                PointF[] tri = new PointF[]
                {
                    new PointF(tipX - 5, y + h - 1),
                    new PointF(tipX + 5, y + h - 1),
                    new PointF(tipX, y + h + 6)
                };
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(245, 255, 255, 255)))
                using (Pen border = new Pen(Color.FromArgb(220, 60, 70, 95), 1.5f))
                {
                    g.FillPolygon(bg, tri);
                    g.DrawLine(border, tri[0], tri[2]);
                    g.DrawLine(border, tri[1], tri[2]);
                }

                using (SolidBrush textBrush = new SolidBrush(Color.FromArgb(35, 40, 55)))
                using (StringFormat sf = new StringFormat())
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(text, font, textBrush, new RectangleF(x + padX * 0.5f, y + padY * 0.5f, w - padX, h - padY), sf);
                }
            }
        }

        private void DrawMiniTag(Graphics g, string text, float centerX, float bottomY)
        {
            using (Font font = new Font("Segoe UI", 8.5f, FontStyle.Bold))
            {
                SizeF measured = g.MeasureString(text, font);
                float w = measured.Width + 16;
                float h = measured.Height + 8;
                float x = Clamp(centerX - w / 2f, 8, CanvasWidth - w - 8);
                float y = Math.Max(6, bottomY - h - 4);

                using (GraphicsPath pill = RoundedRect(new RectangleF(x, y, w, h), h / 2f))
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(205, 24, 28, 40)))
                using (SolidBrush fg = new SolidBrush(Color.White))
                using (StringFormat sf = new StringFormat())
                {
                    g.FillPath(bg, pill);
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(text, font, fg, new RectangleF(x, y, w, h), sf);
                }
            }
        }

        private GraphicsPath RoundedRect(RectangleF bounds, float radius)
        {
            float d = radius * 2f;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private void ApplyLayeredBitmap(Bitmap bitmap)
        {
            if (!this.IsHandleCreated) return;

            IntPtr screenDc = GetDC(IntPtr.Zero);
            IntPtr memDc = CreateCompatibleDC(screenDc);
            IntPtr hBitmap = IntPtr.Zero;
            IntPtr oldBitmap = IntPtr.Zero;

            try
            {
                hBitmap = bitmap.GetHbitmap(Color.FromArgb(0));
                oldBitmap = SelectObject(memDc, hBitmap);

                SIZE size = new SIZE(bitmap.Width, bitmap.Height);
                POINT pointSource = new POINT(0, 0);
                POINT topPos = new POINT(this.Left, this.Top);
                BLENDFUNCTION blend = new BLENDFUNCTION();
                blend.BlendOp = AC_SRC_OVER;
                blend.BlendFlags = 0;
                blend.SourceConstantAlpha = 255;
                blend.AlphaFormat = AC_SRC_ALPHA;

                UpdateLayeredWindow(this.Handle, screenDc, ref topPos, ref size, memDc, ref pointSource, 0, ref blend, ULW_ALPHA);
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, screenDc);
                if (hBitmap != IntPtr.Zero)
                {
                    SelectObject(memDc, oldBitmap);
                    DeleteObject(hBitmap);
                }
                DeleteDC(memDc);
            }
        }

        private bool IsStartupEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", false))
                {
                    if (key == null) return false;
                    object val = key.GetValue("PokePet");
                    return val != null;
                }
            }
            catch
            {
                return false;
            }
        }

        private void ToggleStartup()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (key == null) return;
                    if (key.GetValue("PokePet") != null)
                    {
                        key.DeleteValue("PokePet", false);
                        ShowSpeech("Removido da inicialização do Windows.", 3.0f);
                    }
                    else
                    {
                        key.SetValue("PokePet", "\"" + Application.ExecutablePath + "\"");
                        ShowSpeech("Vou aparecer sempre que ligar o PC!", 3.5f);
                    }
                }
            }
            catch
            {
                ShowSpeech("Não consegui alterar a inicialização.", 3.0f);
            }
        }

        private void SaveState()
        {
            try
            {
                _state.SavedX = (int)Math.Round(_posX);
                _state.SavedY = (int)Math.Round(_posY);
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("PokemonId=" + _state.PokemonId);
                sb.AppendLine("Style=" + (int)_state.Style);
                sb.AppendLine("IsShiny=" + (_state.IsShiny ? "1" : "0"));
                sb.AppendLine("Level=" + _state.Level);
                sb.AppendLine("Xp=" + _state.Xp);
                sb.AppendLine("Happiness=" + _state.Happiness);
                sb.AppendLine("Fullness=" + _state.Fullness);
                sb.AppendLine("Energy=" + _state.Energy);
                sb.AppendLine("Behavior=" + (int)_state.Behavior);
                sb.AppendLine("Scale=" + _state.Scale.ToString(System.Globalization.CultureInfo.InvariantCulture));
                sb.AppendLine("SoundEnabled=" + (_state.SoundEnabled ? "1" : "0"));
                sb.AppendLine("AutoChatEnabled=" + (_state.AutoChatEnabled ? "1" : "0"));
                sb.AppendLine("TopMost=" + (_state.TopMost ? "1" : "0"));
                sb.AppendLine("SavedX=" + _state.SavedX);
                sb.AppendLine("SavedY=" + _state.SavedY);
                File.WriteAllText(_statePath, sb.ToString(), Encoding.UTF8);
            }
            catch
            {
            }
        }

        private void LoadState()
        {
            if (!File.Exists(_statePath)) return;
            try
            {
                string[] lines = File.ReadAllLines(_statePath, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    int idx = lines[i].IndexOf('=');
                    if (idx <= 0) continue;
                    string k = lines[i].Substring(0, idx).Trim();
                    string v = lines[i].Substring(idx + 1).Trim();
                    int intVal;
                    float floatVal;

                    if (k == "PokemonId" && int.TryParse(v, out intVal)) _state.PokemonId = intVal;
                    else if (k == "Style" && int.TryParse(v, out intVal) && intVal >= 0 && intVal <= 4) _state.Style = (SpriteStyle)intVal;
                    else if (k == "IsShiny") _state.IsShiny = (v == "1");
                    else if (k == "Level" && int.TryParse(v, out intVal)) _state.Level = Math.Max(1, intVal);
                    else if (k == "Xp" && int.TryParse(v, out intVal)) _state.Xp = Math.Max(0, intVal);
                    else if (k == "Happiness" && int.TryParse(v, out intVal)) _state.Happiness = (int)Clamp(intVal, 0, 100);
                    else if (k == "Fullness" && int.TryParse(v, out intVal)) _state.Fullness = (int)Clamp(intVal, 0, 100);
                    else if (k == "Energy" && int.TryParse(v, out intVal)) _state.Energy = (int)Clamp(intVal, 0, 100);
                    else if (k == "Behavior" && int.TryParse(v, out intVal) && intVal >= 0 && intVal <= 2) _state.Behavior = (BehaviorMode)intVal;
                    else if (k == "Scale" && float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out floatVal))
                        _state.Scale = Clamp(floatVal, 1.0f, 3.5f);
                    else if (k == "SoundEnabled") _state.SoundEnabled = (v == "1");
                    else if (k == "AutoChatEnabled") _state.AutoChatEnabled = (v == "1");
                    else if (k == "TopMost") _state.TopMost = (v == "1");
                    else if (k == "SavedX" && int.TryParse(v, out intVal)) _state.SavedX = intVal;
                    else if (k == "SavedY" && int.TryParse(v, out intVal)) _state.SavedY = intVal;
                }
            }
            catch
            {
            }
        }

        private void OnPetFormClosing(object sender, FormClosingEventArgs e)
        {
            SaveState();
            if (_tickTimer != null) _tickTimer.Stop();
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
            DisposeFrames();
            if (_canvas != null) _canvas.Dispose();
        }

        private static float Clamp(float v, float min, float max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }
    }

    public static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        public static void Main()
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, "PokePetDesktopSingleInstanceMutex", out createdNew))
            {
                if (!createdNew)
                {
                    MessageBox.Show("O PokePet já está aberto no cantinho da tela (ou na bandeja do sistema)!", "PokePet", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                try { SetProcessDPIAware(); } catch { }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new PetForm());
            }
        }
    }
}
