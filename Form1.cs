using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace gamepampam
{
    public partial class Form1 : Form
    {
        // Перечисление падающих объектов
        private enum FallingKind
        {
            Snow,
            Cookie,
            Candy,
            Ball,
            Hazard
        }

        //Внутренний класс, описывающий один падающий объект
        private sealed class FallingObj
        {
            public RectangleF Rect { get; set; }
            public float Speed { get; set; }
            public FallingKind Kind { get; set; }
            public Image? Sprite { get; set; }
        }
        // Список всех падающих объектов, которые сейчас на экране
        private readonly List<FallingObj> fallingObjects = [];
        // Генератор случайных чисел
        private readonly Random random = new();
        private readonly Dictionary<string, Image> spriteCache = [];

        // Переменные для хранения картинок фона, елки, сосулек, кота и экрана заморозки
        private Image? groundSprite;
        private Image? treeSprite;
        private Image? iciclesSprite;
        private Image? catSprite;
        private Image? frozenSprite;

        // Прямоугольник кота, его координаты и размеры
        private RectangleF playerRect;
        // Координаты для сугроба и линии, на которой стоят кот и елка
        private int groundY;
        private int groundH;
        private int standY;
        // Игровые переменные
        private int score = 0;
        private int savedBestRecord = 0;
        private int baseFallSpeed = 7;
        // Флаги состояния игры
        private bool isPaused = false; // на паузе
        private bool isGameOver = false; // окончена
        private bool moveLeft = false; // зажатие клавиши влево
        private bool moveRight = false; // зажатие клавиши вправо

        // Путь к файлу с рекордами
        private readonly string recordsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "records.txt");
        private List<int> records = [];
        // Таймеры
        private System.Windows.Forms.Timer? gameTimer;
        private System.Windows.Forms.Timer? spawnTimer;
        // Элементы интерфейса (текст, кнопки)
        private Label? scoreLabel;
        private Label? bestLabel;
        private Label? stateLabel;
        private Button? pauseButton;
        private Button? restartButton;

        public Form1()
        {
            InitializeComponent();
            SetupGame();
        }
        // Метод для очистки старых элементов, если они случайно остались в дизайнере
        private void ClearLegacyDesignerControls()
        {
            for (int i = this.Controls.Count - 1; i >= 0; i--)
            {
                Control c = this.Controls[i];
                if (c is PictureBox || c is Label || c is Button || c is Panel || c is ListBox)
                {
                    this.Controls.RemoveAt(i);
                    c.Dispose();
                }
            }
        }
        // Основной метод настройки игры
        private void SetupGame()
        {
            ClearLegacyDesignerControls();
            // Настройка окна игры
            this.Text = "Помогите! На меня падает всякое";
            this.ClientSize = new Size(600, 600);
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.BackColor = Color.FromArgb(135, 206, 250);
            this.KeyPreview = true;
            this.DoubleBuffered = true;// Убирает мерцание картинок

            LoadRecords();
            savedBestRecord = records.Count > 0 ? records[0] : 0;
            // Загружаем картинки
            groundSprite = LoadSprite("snow_ground2.png", "snow_ground.png", "snow_ground.jpg", "snow2.jpg");
            treeSprite = LoadSprite("tree.png", "tree.jpg");
            iciclesSprite = LoadSprite("icicles.png", "icicles.jpg");
            catSprite = LoadSprite("cat.png", "cat.jpg");
            frozenSprite = LoadSprite("frozen.png", "frozen.jpg");

            // Настраивание высоты снега и линии, на которой стоят объекты
            groundH = 115;
            groundY = this.ClientSize.Height - groundH;
            standY = this.ClientSize.Height - 12;
            playerRect = new RectangleF(250, standY - 68, 58, 68);
            // Создание и настройка элементов интерфейса
            scoreLabel = new Label
            {
                Text = "Счёт: 0",
                Font = new Font("Segoe UI", 16, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.Transparent,
                Location = new Point(15, 82),
                AutoSize = true
            };
            this.Controls.Add(scoreLabel);

            bestLabel = new Label
            {
                Text = $"Рекорд: {savedBestRecord}",
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.Transparent,
                Location = new Point(15, 114),
                AutoSize = true
            };
            this.Controls.Add(bestLabel);

            pauseButton = new Button
            {
                Text = "Пауза (Esc)",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Location = new Point(475, 82),
                Size = new Size(110, 32),
                BackColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            pauseButton.Click += (s, e) =>
            {
                TogglePause();
                this.Focus();
            };
            this.Controls.Add(pauseButton);

            stateLabel = new Label
            {
                Text = "",
                Font = new Font("Segoe UI", 24, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.Transparent,
                Location = new Point(100, 195),
                Size = new Size(400, 95),
                TextAlign = ContentAlignment.MiddleCenter,
                Visible = false
            };
            this.Controls.Add(stateLabel);

            restartButton = new Button
            {
                Text = "Согреться",
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                Location = new Point(225, 300),
                Size = new Size(150, 42),
                BackColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Visible = false
            };
            restartButton.Click += (s, e) =>
            {
                RestartGame();
                this.Focus();
            };
            this.Controls.Add(restartButton);

            this.KeyDown -= Form1_KeyDown;
            this.KeyUp -= Form1_KeyUp;
            this.KeyDown += Form1_KeyDown;
            this.KeyUp += Form1_KeyUp;
            // Настройка таймеров
            gameTimer = new System.Windows.Forms.Timer { Interval = 20 };
            gameTimer.Tick += GameTimer_Tick;

            spawnTimer = new System.Windows.Forms.Timer { Interval = 850 };
            spawnTimer.Tick += SpawnTimer_Tick;

            SpawnFallingObject();// первый предмет
            gameTimer.Start();
            spawnTimer.Start();
            this.Focus();
        }
        // Перехват нажатий клавиш на уровне формы (чтобы управление не "залипало")
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            if (key == Keys.Left || key == Keys.A)
            {
                moveLeft = true;
                return true;
            }
            if (key == Keys.Right || key == Keys.D)
            {
                moveRight = true;
                return true;
            }
            if (key == Keys.Escape)
            {
                TogglePause();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
        // Метод загрузки картинок с диска в кэш
        private Image? LoadSprite(params string[] filenames)
        {
            foreach (string name in filenames)
            {
                string fullPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, name);
                if (!File.Exists(fullPath)) continue;

                if (spriteCache.TryGetValue(fullPath, out Image? cached))
                    return cached;

                using Image src = Image.FromFile(fullPath);
                Bitmap bmp = new(src.Width, src.Height, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.DrawImage(src, 0, 0, src.Width, src.Height);
                }
                spriteCache[fullPath] = bmp;
                return bmp;
            }
            return null;
        }
        // Событие таймера появления предметов
        private void SpawnTimer_Tick(object? sender, EventArgs e)
        {
            if (isPaused || isGameOver) return;
            SpawnFallingObject();
        }
        // Создание нового падающего предмета
        private void SpawnFallingObject()
        {
            int roll = random.Next(100);
            FallingKind kind;
            Image? sprite;

            if (roll < 35)
            {
                kind = FallingKind.Snow;
                sprite = LoadSprite("snow.png", "snowflake.png", "snow.jpg", "snowflake.jpg");
            }
            else if (roll < 55)
            {
                kind = FallingKind.Cookie;
                sprite = LoadSprite("cookie.png", "cookie.jpg");
            }
            else if (roll < 75)
            {
                kind = FallingKind.Candy;
                sprite = LoadSprite("candy.png", "candy.jpg");
            }
            else if (roll < 90)
            {
                kind = FallingKind.Ball;
                sprite = LoadSprite("ball.png", "ball.jpg");
            }
            else
            {
                kind = FallingKind.Hazard;
                sprite = LoadSprite("hazard.png", "spike.png");
            }

            float size = 46f;
            fallingObjects.Add(new FallingObj
            {
                Kind = kind,
                Sprite = sprite,
                Speed = baseFallSpeed + random.Next(0, 4),
                Rect = new RectangleF(random.Next(15, this.ClientSize.Width - (int)size - 15), -size, size, size)
            });
        }
        // Главный игровой цикл
        private void GameTimer_Tick(object? sender, EventArgs e)
        {
            if (isPaused || isGameOver) return;
            // Движение кота
            float moveSpeed = 9f;
            if (moveLeft && playerRect.Left > 0)
                playerRect.X = Math.Max(0, playerRect.X - moveSpeed);
            if (moveRight && playerRect.Right < this.ClientSize.Width)
                playerRect.X = Math.Min(this.ClientSize.Width - playerRect.Width, playerRect.X + moveSpeed);

            playerRect.Y = standY - playerRect.Height;
            // Создаем зону столкновения для кота, чуть меньше самой картинки
            RectangleF hitbox = new(
                playerRect.X + 10,
                playerRect.Y + 8,
                Math.Max(10, playerRect.Width - 20),
                Math.Max(10, playerRect.Height - 12)
            );
            // Проходим по всем падающим объектам
            for (int i = fallingObjects.Count - 1; i >= 0; i--)
            {
                FallingObj obj = fallingObjects[i];
                obj.Rect = new RectangleF(obj.Rect.X, obj.Rect.Y + obj.Speed, obj.Rect.Width, obj.Rect.Height);
                // Проходим по всем падающим объектам
                if (obj.Rect.IntersectsWith(hitbox))
                {
                    fallingObjects.RemoveAt(i);
                    TriggerGameOver();
                    return;
                }
                // Если объект упал ниже земли - удаляем его и даем очки
                if (obj.Rect.Bottom >= standY)
                {
                    fallingObjects.RemoveAt(i);
                    AddScore(10);
                }
            }

            this.Invalidate();
        }
        // Начисление очков и усложнение игры
        private void AddScore(int delta)
        {
            score += delta;
            if (scoreLabel != null)
                scoreLabel.Text = $"Счёт: {score}";

            baseFallSpeed = 7 + (score / 100);
            if (spawnTimer != null)
                spawnTimer.Interval = Math.Max(360, 850 - (score * 3));
        }
        // Отрисовка всей графики на экране
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;

            // снег
            if (groundSprite != null)
            {
                g.DrawImage(groundSprite, 0, groundY, this.ClientSize.Width, groundH);
            }

            // Сосульки
            if (iciclesSprite != null)
            {
                g.DrawImage(iciclesSprite, 0, 0, this.ClientSize.Width, 75);
            }

            // Ёлка 
            if (treeSprite != null)
            {
                int treeW = 105;
                int treeH = 135;
                g.DrawImage(treeSprite, 465, standY - treeH, treeW, treeH);
            }

            // Кот 
            if (catSprite != null)
            {
                g.DrawImage(catSprite, playerRect);
            }
            else
            {
                g.FillEllipse(Brushes.DarkSlateGray, playerRect);
            }

            // Падающие предметы поверх всего
            foreach (var obj in fallingObjects)
            {
                if (obj.Sprite != null)
                {
                    g.DrawImage(obj.Sprite, obj.Rect);
                }
                else
                {
                    g.FillEllipse(Brushes.Crimson, obj.Rect);
                }
            }

            // Заморозка при паузе или проигрыше
            if ((isPaused || isGameOver) && frozenSprite != null)
            {
                g.DrawImage(frozenSprite, 0, 0, this.ClientSize.Width, this.ClientSize.Height);
            }
        }
        // Постановка на паузу
        private void TogglePause()
        {
            if (isGameOver) return;

            isPaused = !isPaused;
            if (gameTimer != null) gameTimer.Enabled = !isPaused;
            if (spawnTimer != null) spawnTimer.Enabled = !isPaused;
            if (pauseButton != null) pauseButton.Text = isPaused ? "Продолжить (Esc)" : "Пауза (Esc)";

            if (stateLabel != null)
            {
                stateLabel.Text = "ПАУЗА";
                stateLabel.Visible = isPaused;
                stateLabel.BringToFront();
            }
            this.Invalidate();
        }
        // Конец игры (проигрыш)
        private void TriggerGameOver()
        {
            if (isGameOver) return;

            isGameOver = true;
            moveLeft = false;
            moveRight = false;
            gameTimer?.Stop();
            spawnTimer?.Stop();
            // Сохранение рекорда
            if (score > 0)
            {
                records.Add(score);
                records = records.OrderByDescending(x => x).Take(5).ToList();
                File.WriteAllLines(recordsPath, records.Select(x => x.ToString()));
                savedBestRecord = records[0];
            }

            if (bestLabel != null)
                bestLabel.Text = $"Рекорд: {savedBestRecord}";

            if (stateLabel != null)
            {
                stateLabel.Text = $"ВЫ ЗАМЁРЗЛИ!\nСчёт: {score}";
                stateLabel.Visible = true;
                stateLabel.BringToFront();
            }
            if (restartButton != null)
            {
                restartButton.Visible = true;
                restartButton.BringToFront();
            }

            this.Invalidate();
        }
        // Сохранение рекорда
        private void RestartGame()
        {
            fallingObjects.Clear();
            score = 0;
            baseFallSpeed = 7;
            if (spawnTimer != null) spawnTimer.Interval = 850;
            isPaused = false;
            isGameOver = false;
            moveLeft = false;
            moveRight = false;

            if (scoreLabel != null) scoreLabel.Text = "Счёт: 0";
            if (bestLabel != null) bestLabel.Text = $"Рекорд: {savedBestRecord}";
            if (stateLabel != null) stateLabel.Visible = false;
            if (restartButton != null) restartButton.Visible = false;
            if (pauseButton != null) pauseButton.Text = "Пауза (Esc)";
            playerRect.X = 250;

            SpawnFallingObject();
            gameTimer?.Start();
            spawnTimer?.Start();
            this.Invalidate();
        }
        // Обработка нажатия клавиш
        private void Form1_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.A) moveLeft = true;
            else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.D) moveRight = true;
            else if (e.KeyCode == Keys.Escape) TogglePause();
        }
        // Обработка отпускания клавиш
        private void Form1_KeyUp(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.A) moveLeft = false;
            else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.D) moveRight = false;
        }
        // Загрузка рекордов из файла
        private void LoadRecords()
        {
            records.Clear();
            if (!File.Exists(recordsPath)) return;

            foreach (string line in File.ReadAllLines(recordsPath))
            {
                if (int.TryParse(line.Trim(), out int val))
                    records.Add(val);
            }
            records = records.OrderByDescending(x => x).Take(5).ToList();
        }
    }
}