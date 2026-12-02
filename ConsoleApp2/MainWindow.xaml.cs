using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace ConsoleApp2;

public partial class MainWindow : Window
{
    private enum ParticleMode
    {
        None,
        Sakura,
        Embers,
        PoliceRaid
    }

    private sealed class PixelParticle
    {
        public required Rectangle Rect { get; init; }
        public double X { get; set; }
        public double Y { get; set; }
        public double Vx { get; set; }
        public double Vy { get; set; }
        public double Phase { get; set; }
    }

    private readonly Dictionary<string, BitmapImage> _imageCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<PixelParticle> _particles = new();
    private readonly Random _rng = new();
    private readonly DispatcherTimer _animTimer;

    private ParticleMode _particleMode = ParticleMode.Sakura;
    private int _policeTickCounter;

    // État global du joueur & sauvegarde
    private Player? _existingSave;
    private Player _player = new();

    // État création personnage & Easter Eggs d'âge
    private string _selectedGender = string.Empty;
    private bool _tentativeMineur;
    private bool _tentativeSenior;
    private bool _easterEggValidated;

    // État du moteur de scénario en cours
    private ScenarioData _currentScenarioData = new();
    private string _currentScenarioFile = ScenarioManager.DefaultFileName;
    private string _currentSituationId = "1";
    private Situation? _currentSituation;
    private int _dateAffectionStart = 20;
    private readonly List<ChoiceRecord> _choiceHistory = new();
    private string? _pendingNextScenarioFile;

    // Pagination & Machine à écrire
    private List<string> _currentBeats = new();
    private int _currentBeatIndex;
    private CancellationTokenSource? _typewriterCts;
    private bool _isTyping;
    private string _currentBeatFullText = string.Empty;

    // Transition après un choix ou fin de scène
    private bool _awaitingPostChoiceAdvance;
    private string _pendingTargetSituationId = string.Empty;
    private bool _awaitingEndingRecap;

    // Plein écran
    private bool _isFullscreen;
    private WindowState _prevWindowState;
    private WindowStyle _prevWindowStyle;

    public MainWindow()
    {
        InitializeComponent();

        ScenarioManager.VerifierFichiersScenariosParDefaut();
        PreloadAssets();

        _animTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(33)
        };
        _animTimer.Tick += AnimTimer_Tick;
        _animTimer.Start();

        ShowTitleScreen();

        Loaded += MainWindow_Loaded;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        var args = Environment.GetCommandLineArgs();
        int idx = Array.FindIndex(args, a => a.Equals("--verify-ui", StringComparison.OrdinalIgnoreCase));
        if (idx >= 0 && idx + 1 < args.Length)
        {
            string outDir = args[idx + 1];
            Directory.CreateDirectory(outDir);
            RetroAudioEngine.IsMuted = true;
            string savePath = SaveManager.GetSavePath();
            bool hadSave = File.Exists(savePath);
            byte[]? oldSaveBytes = hadSave ? File.ReadAllBytes(savePath) : null;

            await Task.Delay(150);
            File.WriteAllLines(System.IO.Path.Combine(outDir, "asset_log.txt"), _assetLogs.Concat([
                $"TitleJules Source={TitleJulesImage.Source != null} Actual={TitleJulesImage.ActualWidth}x{TitleJulesImage.ActualHeight}"
            ]));
            SaveStagePng(System.IO.Path.Combine(outDir, "1_title.png"));

            ShowCharacterCreationScreen();
            PlayerNameInput.Text = "Camille";
            PlayerAgeInput.Text = "16";
            SelectGender("Femme");
            ValidateCreation_Click(this, new RoutedEventArgs());
            await Task.Delay(120);
            SaveStagePng(System.IO.Path.Combine(outDir, "2_creation_easter_egg.png"));

            _player = new Player { Name = "Camille", Age = 21, Gender = "Femme", Affection = 20 };
            HideAllScreens();
            GameplayScreenPanel.Visibility = Visibility.Visible;
            LoadDateFile("situation_parc.txt", "2", showIntroModal: false, isResuming: false);
            _player.Affection = 55;
            UpdateHud();
            SkipTypewriterImmediately();
            await Task.Delay(280);
            SaveStagePng(System.IO.Path.Combine(outDir, "3_gameplay_choices.png"));

            _choiceHistory.Add(new ChoiceRecord { SceneTitle = "Le café renversé", ChoiceText = "Oui c'est bien moi ! Merci pour le réflexe, Jules.", AffectionChange = 15 });
            _choiceHistory.Add(new ChoiceRecord { SceneTitle = "Le stand de glaces", ChoiceText = "Avec grand plaisir, je choisis le parfum !", AffectionChange = 20 });
            ShowDateRecapScreen();
            await Task.Delay(120);
            SaveStagePng(System.IO.Path.Combine(outDir, "4_recap.png"));

            _player.Affection = 95;
            ShowPoliceCreditsScreen();
            await Task.Delay(120);
            SaveStagePng(System.IO.Path.Combine(outDir, "5_police_credits.png"));

            if (hadSave && oldSaveBytes != null) File.WriteAllBytes(savePath, oldSaveBytes);
            else if (File.Exists(savePath)) File.Delete(savePath);

            Close();
        }
    }

    private void SaveStagePng(string filePath)
    {
        RootStageGrid.UpdateLayout();
        var rtb = new RenderTargetBitmap(1280, 720, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(RootStageGrid);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(rtb));
        using var fs = File.Create(filePath);
        encoder.Save(fs);
    }

    // =========================================================================
    // CHARGEMENT DES ASSETS PIXEL ART (PACK URI EMBARQUÉS DANS L'EXE)
    // =========================================================================

    private void PreloadAssets()
    {
        string[] backgrounds =
        [
            "bg_title.jpg",
            "bg_parc.jpg",
            "bg_ecole_couloir.jpg",
            "bg_ecole_classe.jpg",
            "bg_ecole_toit.jpg",
            "bg_maison_cosy.jpg",
            "bg_maison_police.jpg"
        ];

        string[] sprites =
        [
            "jules_smile.png",
            "jules_flirt.png",
            "jules_blush.png",
            "jules_sad.png",
            "jules_intimate.png",
            "jules_arrested.png"
        ];

        foreach (var bg in backgrounds)
        {
            LoadPackImage(bg, $"pack://application:,,,/Assets/Backgrounds/{bg}");
        }

        foreach (var sp in sprites)
        {
            LoadPackImage(sp, $"pack://application:,,,/Assets/Sprites/{sp}");
        }
    }

    private readonly List<string> _assetLogs = new();

    private void LoadPackImage(string key, string packUri)
    {
        try
        {
            var sri = Application.GetResourceStream(new Uri(packUri, UriKind.Absolute));
            if (sri == null)
            {
                _assetLogs.Add($"NULL stream: {key}");
                return;
            }
            using var stream = sri.Stream;
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.StreamSource = stream;
            bmp.EndInit();
            bmp.Freeze();
            _imageCache[key] = bmp;
            _assetLogs.Add($"OK: {key} -> {bmp.PixelWidth}x{bmp.PixelHeight} dpi={bmp.DpiX}x{bmp.DpiY}");
        }
        catch (Exception ex)
        {
            _assetLogs.Add($"ERR {key}: {ex.GetType().Name}: {ex.Message}");
        }
    }

    private BitmapImage? GetAsset(string key)
    {
        if (_imageCache.TryGetValue(key, out var bmp)) return bmp;
        if (_imageCache.TryGetValue(key + ".png", out bmp)) return bmp;
        if (_imageCache.TryGetValue(key + ".jpg", out bmp)) return bmp;
        return null;
    }

    private void SetBackground(string bgKey)
    {
        var bmp = GetAsset(bgKey);
        if (bmp != null && MasterBackgroundImage.Source != bmp)
        {
            MasterBackgroundImage.Source = bmp;
        }
    }

    private void SetJulesSprite(Image targetImage, string spriteKey, bool animatePop = false)
    {
        var bmp = GetAsset(spriteKey);
        if (bmp == null) return;

        bool changed = targetImage.Source != bmp;
        targetImage.Source = bmp;

        if (animatePop && changed && targetImage == SceneJulesImage)
        {
            var anim = new DoubleAnimation
            {
                From = 14,
                To = 0,
                Duration = TimeSpan.FromMilliseconds(200),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };
            JulesBounceTransform.BeginAnimation(TranslateTransform.YProperty, anim);
        }
    }

    // =========================================================================
    // SYSTÈME DE PARTICULES PIXEL ART & GYROPHARES
    // =========================================================================

    private void SetParticleMode(ParticleMode mode)
    {
        if (_particleMode == mode && _particles.Count > 0) return;

        _particleMode = mode;
        ParticleCanvas.Children.Clear();
        _particles.Clear();

        PoliceFlashOverlay.Visibility = mode == ParticleMode.PoliceRaid ? Visibility.Visible : Visibility.Collapsed;

        if (mode is ParticleMode.None or ParticleMode.PoliceRaid) return;

        int count = mode == ParticleMode.Sakura ? 34 : 24;
        string[] hexColors = mode == ParticleMode.Sakura
            ? ["#FFB7C5", "#FF85A9", "#FFF0F5", "#FFC8DD"]
            : ["#FFD166", "#FF9F1C", "#FFE6A7", "#F4A261"];

        for (int i = 0; i < count; i++)
        {
            int size = mode == ParticleMode.Sakura ? (_rng.Next(2) == 0 ? 6 : 8) : (_rng.Next(2) == 0 ? 4 : 6);
            var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hexColors[_rng.Next(hexColors.Length)])!;
            var rect = new Rectangle
            {
                Width = size,
                Height = mode == ParticleMode.Sakura ? size - 2 : size,
                Fill = brush,
                Opacity = mode == ParticleMode.Sakura ? 0.82 : 0.55,
                SnapsToDevicePixels = true
            };

            var p = new PixelParticle
            {
                Rect = rect,
                X = _rng.NextDouble() * 1280,
                Y = _rng.NextDouble() * 720,
                Vx = mode == ParticleMode.Sakura ? -0.9 - _rng.NextDouble() * 1.1 : (_rng.NextDouble() - 0.5) * 0.4,
                Vy = mode == ParticleMode.Sakura ? 1.0 + _rng.NextDouble() * 1.4 : -0.4 - _rng.NextDouble() * 0.7,
                Phase = _rng.NextDouble() * Math.PI * 2
            };

            Canvas.SetLeft(rect, p.X);
            Canvas.SetTop(rect, p.Y);
            ParticleCanvas.Children.Add(rect);
            _particles.Add(p);
        }
    }

    private void AnimTimer_Tick(object? sender, EventArgs e)
    {
        if (_particleMode == ParticleMode.PoliceRaid)
        {
            _policeTickCounter++;
            bool bluePhase = (_policeTickCounter / 6) % 2 == 0;
            PoliceFlashOverlay.Background = new SolidColorBrush(
                bluePhase ? Color.FromArgb(62, 0, 72, 255) : Color.FromArgb(62, 255, 18, 52));

            if (PoliceCreditsPanel.Visibility == Visibility.Visible)
            {
                PoliceSirenBannerText.Foreground = new SolidColorBrush(
                    bluePhase ? Color.FromRgb(76, 201, 240) : Color.FromRgb(255, 77, 109));
            }
            return;
        }

        foreach (var p in _particles)
        {
            p.Phase += 0.06;
            p.X += p.Vx + Math.Sin(p.Phase) * 0.45;
            p.Y += p.Vy;

            if (_particleMode == ParticleMode.Sakura)
            {
                if (p.Y > 730) { p.Y = -12; p.X = _rng.NextDouble() * 1340; }
                if (p.X < -20) p.X = 1290;
            }
            else if (_particleMode == ParticleMode.Embers)
            {
                if (p.Y < -10) { p.Y = 725; p.X = _rng.NextDouble() * 1280; }
            }

            Canvas.SetLeft(p.Rect, Math.Round(p.X));
            Canvas.SetTop(p.Rect, Math.Round(p.Y));
        }
    }

    private void TriggerScreenShake(double intensity = 14)
    {
        var animX = new DoubleAnimationUsingKeyFrames
        {
            Duration = TimeSpan.FromMilliseconds(360)
        };
        animX.KeyFrames.Add(new DiscreteDoubleKeyFrame(-intensity, KeyTime.FromPercent(0.10)));
        animX.KeyFrames.Add(new DiscreteDoubleKeyFrame(intensity, KeyTime.FromPercent(0.25)));
        animX.KeyFrames.Add(new DiscreteDoubleKeyFrame(-intensity * 0.7, KeyTime.FromPercent(0.45)));
        animX.KeyFrames.Add(new DiscreteDoubleKeyFrame(intensity * 0.6, KeyTime.FromPercent(0.65)));
        animX.KeyFrames.Add(new DiscreteDoubleKeyFrame(-intensity * 0.3, KeyTime.FromPercent(0.82)));
        animX.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromPercent(1.0)));

        StageShakeTransform.BeginAnimation(TranslateTransform.XProperty, animX);
    }

    // =========================================================================
    // NAVIGATION ENTRE LES ÉCRANS
    // =========================================================================

    private void HideAllScreens()
    {
        CancelTypewriter();
        TitleScreenPanel.Visibility = Visibility.Collapsed;
        CreationScreenPanel.Visibility = Visibility.Collapsed;
        GameplayScreenPanel.Visibility = Visibility.Collapsed;
        RecapScreenPanel.Visibility = Visibility.Collapsed;
        PoliceCreditsPanel.Visibility = Visibility.Collapsed;
    }

    private void ShowTitleScreen()
    {
        HideAllScreens();
        HomeMenuTopButton.Visibility = Visibility.Collapsed;
        BackdropDimOverlay.Background = new SolidColorBrush(Color.FromArgb(45, 14, 6, 24));

        SetBackground("bg_title.jpg");
        SetJulesSprite(TitleJulesImage, "jules_flirt");
        SetParticleMode(ParticleMode.Sakura);
        RetroAudioEngine.PlayBgm(BgmTrack.Title);

        _existingSave = SaveManager.SaveExists() ? SaveManager.Load() : null;

        if (_existingSave != null)
        {
            SaveSlotContainer.Visibility = Visibility.Visible;
            FirstTimeStartButton.Visibility = Visibility.Collapsed;

            SavePlayerSummaryText.Text = $"👤 Joueur : {_existingSave.Name} ({_existingSave.Age} ans • {_existingSave.Gender})";
            SaveLoveSummaryText.Text = $"♥ Amour  : {_existingSave.Affection}% ({ScenarioManager.GetStatusAffection(_existingSave.Affection)})";

            string prog = _existingSave.EstJeuTermine
                ? "★ Aventure terminée !"
                : $"{_existingSave.CurrentDateTitle} (Scène {_existingSave.CurrentSituationId})";
            SaveProgressSummaryText.Text = $"📍 Lieu   : {prog}";
            SaveDateSummaryText.Text = _existingSave.SaveDate.ToString("dd/MM/yyyy HH:mm");

            if (_existingSave.EstJeuTermine)
            {
                SaveFinishedNoticeBorder.Visibility = Visibility.Visible;
                PrimarySaveActionButton.Content = "↻ RECOMMENCER L'AVENTURE (MÊME PROFIL)";
            }
            else
            {
                SaveFinishedNoticeBorder.Visibility = Visibility.Collapsed;
                PrimarySaveActionButton.Content = "▶ CHARGER & REPRENDRE LA PARTIE";
            }
        }
        else
        {
            SaveSlotContainer.Visibility = Visibility.Collapsed;
            FirstTimeStartButton.Visibility = Visibility.Visible;
        }

        TitleScreenPanel.Visibility = Visibility.Visible;
    }

    private void PrimarySaveAction_Click(object sender, RoutedEventArgs e)
    {
        if (_existingSave == null) return;
        RetroAudioEngine.PlayClick();

        if (_existingSave.EstJeuTermine)
        {
            _player = _existingSave;
            _player.CurrentScenario = "situation_parc.txt";
            _player.CurrentSituationId = "1";
            _player.CurrentDateTitle = "Le Date au Parc";
            _player.Affection = 20;
            _player.EstJeuTermine = false;
            SaveManager.Save(_player);
            StartScenarioSession(_player, isResumeMidGame: false);
        }
        else
        {
            _player = _existingSave;
            StartScenarioSession(_player, isResumeMidGame: true);
        }
    }

    private void NewGameButton_Click(object sender, RoutedEventArgs e)
    {
        RetroAudioEngine.PlayClick();
        ShowCharacterCreationScreen();
    }

    // =========================================================================
    // ÉCRAN DE CRÉATION DU JOUEUR + EASTER EGGS DE L'ÂGE (<18 & >65)
    // =========================================================================

    private void ShowCharacterCreationScreen()
    {
        HideAllScreens();
        HomeMenuTopButton.Visibility = Visibility.Visible;
        BackdropDimOverlay.Background = new SolidColorBrush(Color.FromArgb(115, 12, 5, 22));

        SetBackground("bg_title.jpg");
        SetJulesSprite(CreationJulesImage, "jules_smile");
        SetParticleMode(ParticleMode.Sakura);
        RetroAudioEngine.PlayBgm(BgmTrack.Title);

        PlayerNameInput.Text = string.Empty;
        PlayerAgeInput.Text = string.Empty;
        _selectedGender = string.Empty;
        _tentativeMineur = false;
        _tentativeSenior = false;
        _easterEggValidated = false;

        UpdateGenderButtonsVisual();
        if (ExtendedGenderComboBox != null) ExtendedGenderComboBox.SelectedIndex = 0;
        CreationAlertBorder.Visibility = Visibility.Collapsed;
        CreationSpeechBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(255, 209, 102));
        CreationSpeechText.Text = "\"Salut ! Dis-moi comment tu t'appelles avant notre premier rendez-vous...\"";
        ValidateCreationButton.Content = "♥ VALIDER ET RENCONTRER JULES ▶";

        CreationScreenPanel.Visibility = Visibility.Visible;
        PlayerNameInput.Focus();
    }

    private void GenderBtnHomme_Click(object sender, RoutedEventArgs e) => SelectGender("Homme", resetCombo: true);
    private void GenderBtnFemme_Click(object sender, RoutedEventArgs e) => SelectGender("Femme", resetCombo: true);
    private void GenderBtnNb_Click(object sender, RoutedEventArgs e) => SelectGender("Non-binaire", resetCombo: true);

    private void ExtendedGenderComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || ExtendedGenderComboBox == null) return;
        if (ExtendedGenderComboBox.SelectedIndex > 0 && ExtendedGenderComboBox.SelectedItem is ComboBoxItem item && item.Content is string label)
        {
            SelectGender(label, resetCombo: false);
        }
    }

    private void SelectGender(string gender, bool resetCombo = false)
    {
        RetroAudioEngine.PlayClick();
        _selectedGender = gender;
        if (resetCombo && ExtendedGenderComboBox != null)
        {
            ExtendedGenderComboBox.SelectedIndex = 0;
        }
        UpdateGenderButtonsVisual();
    }

    private void UpdateGenderButtonsVisual()
    {
        StyleGenderBtn(GenderBtnHomme, _selectedGender == "Homme");
        StyleGenderBtn(GenderBtnFemme, _selectedGender == "Femme");
        StyleGenderBtn(GenderBtnNb, !string.IsNullOrEmpty(_selectedGender) && _selectedGender != "Homme" && _selectedGender != "Femme");
    }

    private static void StyleGenderBtn(Button btn, bool active)
    {
        btn.Background = new SolidColorBrush(active ? Color.FromRgb(217, 30, 99) : Color.FromRgb(45, 22, 59));
        btn.BorderBrush = new SolidColorBrush(active ? Color.FromRgb(255, 209, 102) : Color.FromRgb(255, 107, 157));
    }

    private void PlayerAgeInput_TextChanged(object sender, TextChangedEventArgs e)
    {
        // Si l'utilisateur modifie son âge après avoir déclenché la validation finale de l'easter egg,
        // on réajuste le libellé du bouton tout en conservant l'état de la 1ère tentative !
        if (_easterEggValidated)
        {
            _easterEggValidated = false;
            ValidateCreationButton.Content = "♥ VALIDER ET RENCONTRER JULES ▶";
        }
    }

    private void ShowCreationFeedback(string message, bool isError)
    {
        CreationAlertBorder.Visibility = Visibility.Visible;
        CreationAlertBorder.Background = new SolidColorBrush(isError ? Color.FromRgb(74, 16, 38) : Color.FromRgb(58, 22, 78));
        CreationAlertBorder.BorderBrush = new SolidColorBrush(isError ? Color.FromRgb(255, 77, 109) : Color.FromRgb(255, 209, 102));
        CreationAlertText.Text = message;
    }

    private void ValidateCreation_Click(object sender, RoutedEventArgs e)
    {
        string inputName = PlayerNameInput.Text.Trim();
        if (string.IsNullOrWhiteSpace(inputName))
        {
            RetroAudioEngine.PlayLoveDown();
            SetJulesSprite(CreationJulesImage, "jules_sad");
            ShowCreationFeedback("[X] Le nom ne peut pas être vide. Veuillez réessayer.", isError: true);
            CreationSpeechText.Text = "\"Hé, j'aimerais au moins connaître ton prénom !\"";
            PlayerNameInput.Focus();
            return;
        }

        string inputAge = PlayerAgeInput.Text.Trim();
        if (!int.TryParse(inputAge, out int age) || age <= 0)
        {
            RetroAudioEngine.PlayLoveDown();
            SetJulesSprite(CreationJulesImage, "jules_sad");
            ShowCreationFeedback("[X] Veuillez entrer un âge valide (ex: 20).", isError: true);
            PlayerAgeInput.Focus();
            return;
        }

        if (string.IsNullOrWhiteSpace(_selectedGender))
        {
            RetroAudioEngine.PlayLoveDown();
            ShowCreationFeedback("[X] Veuillez sélectionner votre sexe (Homme, Femme ou Non-binaire).", isError: true);
            return;
        }

        // Easter Egg < 18 ans (exactement comme dans Program.cs)
        if (age < 18)
        {
            if (!_tentativeMineur)
            {
                _tentativeMineur = true;
                RetroAudioEngine.PlayPoliceSiren();
                TriggerScreenShake(10);
                SetJulesSprite(CreationJulesImage, "jules_arrested");
                const string msg1 = "Je vais appeler les flics , le beau Jules ne fréquente pas les mineurs";
                ShowCreationFeedback($"🚨 {msg1}", isError: true);
                CreationSpeechBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(255, 77, 109));
                CreationSpeechText.Text = $"\"{msg1}\"";
                return;
            }

            if (!_easterEggValidated)
            {
                _easterEggValidated = true;
                RetroAudioEngine.PlayLoveUp();
                SetJulesSprite(CreationJulesImage, "jules_flirt");
                const string msg2 = "Oh après tout l'age n'est qu'un concept moderne établie par des gens trop peu ouvert d'esprit";
                ShowCreationFeedback($"✨ {msg2}", isError: false);
                CreationSpeechBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(255, 209, 102));
                CreationSpeechText.Text = $"\"{msg2}\"";
                ValidateCreationButton.Content = "♥ C'EST PARTI POUR LE RENDEZ-VOUS ▶";
                return;
            }
        }
        // Easter Egg > 65 ans (exactement comme dans Program.cs)
        else if (age > 65)
        {
            if (!_tentativeSenior)
            {
                _tentativeSenior = true;
                RetroAudioEngine.PlayLoveDown();
                TriggerScreenShake(8);
                SetJulesSprite(CreationJulesImage, "jules_sad");
                const string msg1 = "Désolé mais le beau Jules ne mange pas de pomme Granny";
                ShowCreationFeedback($"🍏 {msg1}", isError: true);
                CreationSpeechBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(255, 77, 109));
                CreationSpeechText.Text = $"\"{msg1}\"";
                return;
            }

            if (!_easterEggValidated)
            {
                _easterEggValidated = true;
                RetroAudioEngine.PlayLoveUp();
                SetJulesSprite(CreationJulesImage, "jules_smile");
                const string msg2 = "Bon allé pourquoi pas se laisser une petite chance, on peut se trouver un point commun";
                ShowCreationFeedback($"💖 {msg2}", isError: false);
                CreationSpeechBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(255, 209, 102));
                CreationSpeechText.Text = $"\"{msg2}\"";
                ValidateCreationButton.Content = "♥ C'EST PARTI POUR LE RENDEZ-VOUS ▶";
                return;
            }
        }

        // Création finale et sauvegarde initiale
        RetroAudioEngine.PlayFanfare();
        _player = new Player
        {
            Name = inputName,
            Age = age,
            Gender = _selectedGender,
            Affection = 20,
            CurrentScenario = "situation_parc.txt",
            CurrentSituationId = "1",
            CurrentDateTitle = "Le Date au Parc",
            EstJeuTermine = false
        };

        SaveManager.Save(_player);
        StartScenarioSession(_player, isResumeMidGame: false);
    }

    // =========================================================================
    // MOTEUR D'EXÉCUTION DES SCÉNARIOS & RENDEZ-VOUS
    // =========================================================================

    private void StartScenarioSession(Player player, bool isResumeMidGame)
    {
        HideAllScreens();
        HomeMenuTopButton.Visibility = Visibility.Visible;
        BackdropDimOverlay.Background = new SolidColorBrush(Color.FromArgb(24, 10, 4, 18));

        _currentScenarioFile = string.IsNullOrWhiteSpace(player.CurrentScenario)
            ? ScenarioManager.DefaultFileName
            : player.CurrentScenario;

        LoadDateFile(_currentScenarioFile, isResumeMidGame ? player.CurrentSituationId : "1", showIntroModal: true, isResuming: isResumeMidGame);
        GameplayScreenPanel.Visibility = Visibility.Visible;
    }

    private void LoadDateFile(string scenarioFileName, string targetSituationId, bool showIntroModal, bool isResuming)
    {
        string path = ScenarioManager.GetScenarioFilePath(scenarioFileName);
        _currentScenarioData = ScenarioManager.LireFichierScenario(path);
        _currentScenarioFile = System.IO.Path.GetFileName(path);

        if (_currentScenarioData.Situations.Count == 0)
        {
            MessageBox.Show($"Impossible de charger le scénario '{scenarioFileName}'.", "Erreur de scénario", MessageBoxButton.OK, MessageBoxImage.Error);
            ShowTitleScreen();
            return;
        }

        _dateAffectionStart = _player.Affection;
        _choiceHistory.Clear();
        _pendingNextScenarioFile = _currentScenarioData.DefaultNextScenario;

        if (!string.IsNullOrWhiteSpace(targetSituationId) && _currentScenarioData.Situations.ContainsKey(targetSituationId))
        {
            _currentSituationId = targetSituationId;
        }
        else
        {
            _currentSituationId = _currentScenarioData.Situations.ContainsKey("1")
                ? "1"
                : _currentScenarioData.Situations.Keys.First();
        }

        UpdateHud();
        ApplyVisualThemeForScene(_currentScenarioFile, _currentSituationId, beatText: null);

        if (showIntroModal)
        {
            IntroBadgeText.Text = isResuming && _currentSituationId != "1"
                ? "💾 REPRISE AUTOMATIQUE DE VOTRE PARTIE 💾"
                : "🌸 RENDEZ-VOUS AVEC JULES 🌸";

            IntroDateTitleText.Text = $"♥ {_currentScenarioData.DateTitle} ♥";
            if (isResuming && _currentSituationId != "1")
            {
                IntroWelcomeText.Text = $"Bon retour {_player.Name} ({_player.Age} ans, {_player.Gender}) !\nReprise directe à la Scène {_currentSituationId} — Amour actuel : {_player.Affection}%.";
            }
            else if (_currentScenarioFile.Contains("parc", StringComparison.OrdinalIgnoreCase))
            {
                IntroWelcomeText.Text =
                    $"Bienvenue {_player.Name} ({_player.Age} ans, {_player.Gender}) !\n\n" +
                    "Cette rentrée universitaire devait être banale, jusqu'à ton arrivée dans le cours de Jules. " +
                    "Brillant enseignant au charisme fou, il captive la salle dès ses premiers mots... " +
                    "Dès qu'il pose les yeux sur toi, ton cœur rate un battement : il ne te laisse clairement pas indifférent(e) !";
            }
            else
            {
                IntroWelcomeText.Text = $"Lieu actuel : {_currentScenarioData.DateTitle} — Amour avec Jules : {_player.Affection}% ({ScenarioManager.GetStatusAffection(_player.Affection)}).";
            }

            DateIntroOverlay.Visibility = Visibility.Visible;
            ChoicesOverlayPanel.Visibility = Visibility.Collapsed;
        }
        else
        {
            DateIntroOverlay.Visibility = Visibility.Collapsed;
            EnterSituation(_currentSituationId);
        }
    }

    private void StartDateIntroButton_Click(object sender, RoutedEventArgs e) => DismissIntroAndBegin();
    private void DateIntroOverlay_Click(object sender, MouseButtonEventArgs e) => DismissIntroAndBegin();

    private void DismissIntroAndBegin()
    {
        if (DateIntroOverlay.Visibility != Visibility.Visible) return;
        RetroAudioEngine.PlayClick();
        DateIntroOverlay.Visibility = Visibility.Collapsed;
        EnterSituation(_currentSituationId);
    }

    private void EnterSituation(string situationId)
    {
        if (!_currentScenarioData.Situations.TryGetValue(situationId, out var situation))
        {
            if (situationId == "6" && _currentScenarioData.Situations.TryGetValue("EXAMEN", out var examSit))
            {
                situationId = "EXAMEN";
                situation = examSit;
            }
            else if (situationId == "11" && _currentScenarioData.Situations.TryGetValue("4", out var coldSit))
            {
                situationId = "4";
                situation = coldSit;
            }
            else
            {
                ShowDateRecapScreen();
                return;
            }
        }

        _currentSituationId = situationId;
        _currentSituation = situation;
        _awaitingPostChoiceAdvance = false;
        _awaitingEndingRecap = false;

        // Sauvegarde automatique continue scène par scène (comme l'original)
        _player.CurrentScenario = _currentScenarioFile;
        _player.CurrentSituationId = _currentSituationId;
        _player.CurrentDateTitle = _currentScenarioData.DateTitle;
        SaveManager.Save(_player);
        FlashAutoSaveIndicator();

        UpdateHud();

        ChoicesOverlayPanel.Visibility = Visibility.Collapsed;
        SlideJulesHorizontal(toRight: false);
        ReactionBannerBorder.Visibility = Visibility.Collapsed;
        SceneAdvanceButton.Visibility = Visibility.Collapsed;

        string rawSceneTitle = string.IsNullOrWhiteSpace(situation.Title)
            ? $"Scène {situation.Id}"
            : ScenarioManager.RemplacerVariables(situation.Title, _player);
        SceneTitleTagText.Text = $"♥ {rawSceneTitle} ♥";

        string formattedText = ScenarioManager.RemplacerVariables(situation.Text, _player);
        _currentBeats = SplitTextIntoBeats(formattedText);
        _currentBeatIndex = 0;

        DisplayCurrentBeat();
    }

    private static List<string> SplitTextIntoBeats(string fullText)
    {
        var beats = new List<string>();
        if (string.IsNullOrWhiteSpace(fullText))
        {
            beats.Add(string.Empty);
            return beats;
        }

        var paragraphs = fullText
            .Replace("\r\n", "\n")
            .Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (paragraphs.Length <= 1)
        {
            beats.Add(fullText.Trim());
            return beats;
        }

        // Fusionner les interjections très courtes ("CLAC !", "BOOOOOOM !") avec le paragraphe qui suit
        for (int i = 0; i < paragraphs.Length; i++)
        {
            string current = paragraphs[i];
            if (current.Length <= 18 && i + 1 < paragraphs.Length)
            {
                beats.Add(current + "\n" + paragraphs[i + 1]);
                i++;
            }
            else
            {
                beats.Add(current);
            }
        }

        return beats;
    }

    private void DisplayCurrentBeat()
    {
        if (_currentBeats.Count == 0) return;

        string beat = _currentBeats[_currentBeatIndex];
        ApplyVisualThemeForScene(_currentScenarioFile, _currentSituationId, beat);
        UpdateSpeakerNameplate(beat);

        PromptNextIndicator.Visibility = Visibility.Visible;
        PromptNextIndicator.Text = _currentBeatIndex < _currentBeats.Count - 1
            ? "▼ SUITE (CLIC / ESPACE)"
            : "▼ CLIC / ESPACE";

        _ = RunTypewriterAsync(beat);
    }

    private async Task RunTypewriterAsync(string text)
    {
        CancelTypewriter();
        var cts = new CancellationTokenSource();
        _typewriterCts = cts;
        var token = cts.Token;

        _isTyping = true;
        _currentBeatFullText = text;
        DialogueTextBlock.Text = string.Empty;

        bool isJulesLine = SpeakerNameText.Text.Contains("JULES", StringComparison.OrdinalIgnoreCase);

        try
        {
            for (int i = 0; i < text.Length; i++)
            {
                if (token.IsCancellationRequested) break;

                char c = text[i];
                DialogueTextBlock.Text += c;
                DialogueScrollViewer.ScrollToBottom();

                if (char.IsLetterOrDigit(c) && i % 2 == 0)
                {
                    RetroAudioEngine.PlayTextBlip(isJulesLine);
                }

                int pauseMs = 22;
                if (c is '.' or '!' or '?' or ':') pauseMs = 115;
                else if (c is ',' or ';' or '…') pauseMs = 65;
                else if (c == '\n') pauseMs = 45;

                await Task.Delay(pauseMs, token);
            }
        }
        catch (TaskCanceledException)
        {
            // Ignoré lors d'un Skip
        }

        if ( cts == _typewriterCts )
        {
            DialogueTextBlock.Text = _currentBeatFullText;
            _isTyping = false;
            OnBeatFinishedTyping();
        }
    }

    private void SkipTypewriterImmediately()
    {
        if (!_isTyping) return;
        CancelTypewriter();
        DialogueTextBlock.Text = _currentBeatFullText;
        _isTyping = false;
        OnBeatFinishedTyping();
    }

    private void CancelTypewriter()
    {
        if (_typewriterCts != null)
        {
            _typewriterCts.Cancel();
            _typewriterCts.Dispose();
            _typewriterCts = null;
        }
        _isTyping = false;
    }

    private void OnBeatFinishedTyping()
    {
        if (_currentSituation == null) return;

        // S'il reste d'autres paragraphes/beats dans la même scène
        if (_currentBeatIndex < _currentBeats.Count - 1)
        {
            PromptNextIndicator.Visibility = Visibility.Visible;
            PromptNextIndicator.Text = "▼ SUITE (CLIC / ESPACE)";
            return;
        }

        // Dernier beat de la scène atteint !
        if (_currentSituation.IsEnding)
        {
            _awaitingEndingRecap = true;
            PromptNextIndicator.Visibility = Visibility.Collapsed;

            if (!string.IsNullOrWhiteSpace(_currentSituation.NextScenarioFile))
            {
                _pendingNextScenarioFile = _currentSituation.NextScenarioFile;
            }

            if (!string.IsNullOrWhiteSpace(_currentSituation.EndingMessage))
            {
                string endMsg = ScenarioManager.RemplacerVariables(_currentSituation.EndingMessage, _player);
                ShowReactionBanner($"[FIN DU LIEU] {endMsg}", isPositive: true, isNeutralOrEnd: true);
            }

            SceneAdvanceButton.Content = "📊 VOIR LE BILAN DU RENDEZ-VOUS ▶";
            SceneAdvanceButton.Visibility = Visibility.Visible;
            return;
        }

        // Sinon, afficher les choix !
        PromptNextIndicator.Visibility = Visibility.Collapsed;
        ShowChoicesForSituation(_currentSituation);
    }

    private void ShowChoicesForSituation(Situation situation)
    {
        ChoicesStackPanel.Children.Clear();

        foreach (var choice in situation.Choices)
        {
            string label = ScenarioManager.RemplacerVariables(choice.Text, _player);
            var btn = new Button
            {
                Style = (Style)FindResource("ChoiceButtonStyle"),
                Tag = choice,
                Content = new TextBlock
                {
                    Text = $"[{choice.Number}]  {label}",
                    FontFamily = (FontFamily)FindResource("PixelFont"),
                    FontSize = 15,
                    FontWeight = FontWeights.Bold,
                    Foreground = Brushes.White,
                    TextWrapping = TextWrapping.Wrap
                }
            };
            btn.Click += ChoiceButton_Click;
            ChoicesStackPanel.Children.Add(btn);
        }

        SlideJulesHorizontal(toRight: true);
        ChoicesOverlayPanel.Visibility = Visibility.Visible;
    }

    private void ChoiceButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: Choice choice })
        {
            SelectChoice(choice);
        }
    }

    private void SelectChoice(Choice choice)
    {
        if (_currentSituation == null) return;

        ChoicesOverlayPanel.Visibility = Visibility.Collapsed;
        SlideJulesHorizontal(toRight: false);

        // Historique pour le récapitulatif de fin de date
        _choiceHistory.Add(new ChoiceRecord
        {
            SceneTitle = _currentSituation.Title,
            ChoiceText = choice.Text,
            AffectionChange = choice.AffectionChange
        });

        _pendingTargetSituationId = choice.TargetSituationId;

        if (choice.AffectionChange != 0)
        {
            _player.Affection = Math.Clamp(_player.Affection + choice.AffectionChange, 0, 100);
            UpdateHud();
            ShowFloatingLoveToast(choice.AffectionChange);

            bool isMaison = _currentScenarioFile.Contains("maison", StringComparison.OrdinalIgnoreCase);

            if (choice.AffectionChange > 0)
            {
                RetroAudioEngine.PlayLoveUp();
                SetJulesSprite(SceneJulesImage, isMaison ? "jules_intimate" : "jules_blush", animatePop: true);
                ShowReactionBanner($"♥ Jules a adoré cette réponse ! (+{choice.AffectionChange}% d'amour)", isPositive: true);
            }
            else
            {
                RetroAudioEngine.PlayLoveDown();
                TriggerScreenShake(8);
                SetJulesSprite(SceneJulesImage, "jules_sad", animatePop: true);
                ShowReactionBanner($"💔 Jules n'a pas trop aimé cette réponse... ({choice.AffectionChange}% d'amour)", isPositive: false);
            }

            _awaitingPostChoiceAdvance = true;
            SceneAdvanceButton.Content = "CONTINUER ▶";
            SceneAdvanceButton.Visibility = Visibility.Visible;
        }
        else
        {
            RetroAudioEngine.PlayClick();
            ShowReactionBanner("[~] Ce choix n'affecte pas Jules. Il faudra mieux agir la prochaine fois.", isPositive: false, isNeutralOrEnd: true);
            _awaitingPostChoiceAdvance = true;
            SceneAdvanceButton.Content = "CONTINUER ▶";
            SceneAdvanceButton.Visibility = Visibility.Visible;
        }
    }

    private void ShowReactionBanner(string message, bool isPositive, bool isNeutralOrEnd = false)
    {
        ReactionBannerBorder.Visibility = Visibility.Visible;
        if (isNeutralOrEnd)
        {
            ReactionBannerBorder.Background = new SolidColorBrush(Color.FromRgb(36, 25, 68));
            ReactionBannerBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(255, 209, 102));
            ReactionBannerText.Foreground = new SolidColorBrush(Color.FromRgb(255, 229, 153));
        }
        else if (isPositive)
        {
            ReactionBannerBorder.Background = new SolidColorBrush(Color.FromRgb(27, 67, 50));
            ReactionBannerBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(82, 183, 136));
            ReactionBannerText.Foreground = new SolidColorBrush(Color.FromRgb(183, 228, 199));
        }
        else
        {
            ReactionBannerBorder.Background = new SolidColorBrush(Color.FromRgb(89, 13, 34));
            ReactionBannerBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(255, 77, 109));
            ReactionBannerText.Foreground = new SolidColorBrush(Color.FromRgb(255, 204, 213));
        }

        ReactionBannerText.Text = message;
    }

    private void ShowFloatingLoveToast(int delta)
    {
        bool pos = delta > 0;
        FloatingLoveToastText.Text = pos ? $"+{delta}% ♥" : $"{delta}% 💔";
        FloatingLoveToastText.Foreground = new SolidColorBrush(pos ? Color.FromRgb(116, 239, 173) : Color.FromRgb(255, 92, 122));
        FloatingLoveToast.BorderBrush = new SolidColorBrush(pos ? Color.FromRgb(82, 183, 136) : Color.FromRgb(255, 77, 109));

        var fade = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(1300) };
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromPercent(0.12)));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromPercent(0.72)));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromPercent(1.0)));

        var move = new DoubleAnimation
        {
            From = 10,
            To = -36,
            Duration = TimeSpan.FromMilliseconds(1300),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };

        FloatingLoveToast.BeginAnimation(OpacityProperty, fade);
        FloatingToastTransform.BeginAnimation(TranslateTransform.YProperty, move);
    }

    private void SlideJulesHorizontal(bool toRight)
    {
        double targetX = toRight ? 305 : 0;
        var anim = new DoubleAnimation
        {
            To = targetX,
            Duration = TimeSpan.FromMilliseconds(240),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        JulesSlideTransform.BeginAnimation(TranslateTransform.XProperty, anim);
    }

    private void DialogueBox_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        AdvanceDialogueOrStep();
    }

    private void SceneAdvanceButton_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        AdvanceDialogueOrStep();
    }

    private void AdvanceDialogueOrStep()
    {
        if (DateIntroOverlay.Visibility == Visibility.Visible)
        {
            DismissIntroAndBegin();
            return;
        }

        if (_isTyping)
        {
            SkipTypewriterImmediately();
            return;
        }

        if (_currentBeatIndex < _currentBeats.Count - 1)
        {
            RetroAudioEngine.PlayClick();
            _currentBeatIndex++;
            DisplayCurrentBeat();
            return;
        }

        if (_awaitingPostChoiceAdvance)
        {
            _awaitingPostChoiceAdvance = false;
            RetroAudioEngine.PlayClick();
            EnterSituation(_pendingTargetSituationId);
            return;
        }

        if (_awaitingEndingRecap)
        {
            _awaitingEndingRecap = false;
            RetroAudioEngine.PlayFanfare();
            ShowDateRecapScreen();
        }
    }

    // =========================================================================
    // CORRESPONDANCE DYNAMIQUE SCÈNES <-> DÉCORS / SPRITES / MUSIQUE / EFFETS
    // =========================================================================

    private void ApplyVisualThemeForScene(string scenarioFile, string situationId, string? beatText)
    {
        string lowerFile = scenarioFile.ToLowerInvariant();
        string beat = beatText ?? string.Empty;

        // 1. Scénario Maison & Twist Police Nationale
        if (lowerFile.Contains("maison"))
        {
            if (situationId == "4")
            {
                if (beat.Contains("BOOOOOOM", StringComparison.OrdinalIgnoreCase) ||
                    beat.Contains("POLICE NATIONALE", StringComparison.OrdinalIgnoreCase) ||
                    beat.Contains("en caleçon", StringComparison.OrdinalIgnoreCase))
                {
                    SetBackground("bg_maison_police.jpg");
                    SetJulesSprite(SceneJulesImage, "jules_arrested", animatePop: true);
                    SetParticleMode(ParticleMode.PoliceRaid);
                    RetroAudioEngine.PlayBgm(BgmTrack.PoliceRaid);
                    if (beat.Contains("BOOOOOOM", StringComparison.OrdinalIgnoreCase))
                    {
                        RetroAudioEngine.PlayRaidExplosion();
                        TriggerScreenShake(20);
                    }
                    return;
                }

                if (beat.Contains("CLAC", StringComparison.OrdinalIgnoreCase) ||
                    beat.Contains("CAPITAINE", StringComparison.OrdinalIgnoreCase))
                {
                    SetBackground("bg_maison_cosy.jpg");
                    SetJulesSprite(SceneJulesImage, "jules_arrested", animatePop: true);
                    SetParticleMode(ParticleMode.Embers);
                    if (beat.Contains("CLAC", StringComparison.OrdinalIgnoreCase))
                    {
                        RetroAudioEngine.PlayRaidExplosion();
                        TriggerScreenShake(12);
                    }
                    return;
                }
            }

            SetBackground("bg_maison_cosy.jpg");
            SetJulesSprite(SceneJulesImage, "jules_intimate", animatePop: true);
            SetParticleMode(ParticleMode.Embers);
            RetroAudioEngine.PlayBgm(BgmTrack.IntimateNight);
            return;
        }

        // 2. Scénario Examen (ou branche Examen dans le Parc)
        if (lowerFile.Contains("exam") || situationId is "EXAMEN" or "7" or "8" or "9" or "10")
        {
            RetroAudioEngine.PlayBgm(BgmTrack.RomanceDay);
            SetBackground("bg_ecole_classe.jpg");
            SetParticleMode(ParticleMode.None);
            string examSprite = situationId switch
            {
                "7" => "jules_blush",
                "9" or "10" => "jules_sad",
                _ => "jules_smile"
            };
            SetJulesSprite(SceneJulesImage, examSprite, animatePop: true);
            return;
        }

        // 3. Scénario École
        if (lowerFile.Contains("ecole"))
        {
            RetroAudioEngine.PlayBgm(BgmTrack.RomanceDay);
            switch (situationId)
            {
                case "1":
                    SetBackground("bg_ecole_couloir.jpg");
                    SetJulesSprite(SceneJulesImage, "jules_smile", animatePop: true);
                    SetParticleMode(ParticleMode.None);
                    break;
                case "2":
                    SetBackground("bg_ecole_classe.jpg");
                    SetJulesSprite(SceneJulesImage, "jules_flirt", animatePop: true);
                    SetParticleMode(ParticleMode.None);
                    break;
                case "3":
                    SetBackground("bg_ecole_couloir.jpg");
                    SetJulesSprite(SceneJulesImage, "jules_sad", animatePop: true);
                    SetParticleMode(ParticleMode.None);
                    break;
                case "4":
                    SetBackground("bg_ecole_toit.jpg");
                    SetJulesSprite(SceneJulesImage, "jules_flirt", animatePop: true);
                    SetParticleMode(ParticleMode.Sakura);
                    break;
                case "5":
                    SetBackground("bg_ecole_couloir.jpg");
                    SetJulesSprite(SceneJulesImage, "jules_sad", animatePop: true);
                    SetParticleMode(ParticleMode.None);
                    break;
                case "6":
                    SetBackground("bg_title.jpg");
                    SetJulesSprite(SceneJulesImage, "jules_blush", animatePop: true);
                    SetParticleMode(ParticleMode.Sakura);
                    break;
                default:
                    SetBackground("bg_ecole_couloir.jpg");
                    SetJulesSprite(SceneJulesImage, "jules_smile", animatePop: true);
                    SetParticleMode(ParticleMode.None);
                    break;
            }
            return;
        }

        // 3. Scénario Parc (ou scénarios personnalisés créés par le joueur)
        RetroAudioEngine.PlayBgm(BgmTrack.RomanceDay);
        SetBackground("bg_parc.jpg");
        SetParticleMode(ParticleMode.Sakura);

        string sprite = situationId switch
        {
            "3" => "jules_flirt",
            "4" => "jules_sad",
            "5" => "jules_blush",
            _ => "jules_smile"
        };
        SetJulesSprite(SceneJulesImage, sprite, animatePop: true);
    }

    private void UpdateSpeakerNameplate(string beatText)
    {
        if (beatText.Contains("CAPITAINE", StringComparison.OrdinalIgnoreCase) ||
            beatText.Contains("Désolé Jules... Mais le devoir", StringComparison.OrdinalIgnoreCase))
        {
            SpeakerNameplateBorder.Background = new SolidColorBrush(Color.FromRgb(0, 85, 164));
            SpeakerNameplateBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(239, 65, 53));
            SpeakerNameText.Text = $"🚨 CAPITAINE {_player.Name.ToUpperInvariant()} 🚨";
            DialogueFrameBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(76, 201, 240));
            return;
        }

        if (beatText.Contains("POLICE NATIONALE !", StringComparison.OrdinalIgnoreCase))
        {
            SpeakerNameplateBorder.Background = new SolidColorBrush(Color.FromRgb(201, 24, 74));
            SpeakerNameplateBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(255, 255, 255));
            SpeakerNameText.Text = "🚨 BRIGADE D'INTERVENTION 🚨";
            DialogueFrameBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(255, 77, 109));
            return;
        }

        if (beatText.Contains('\"'))
        {
            SpeakerNameplateBorder.Background = new SolidColorBrush(Color.FromRgb(217, 30, 99));
            SpeakerNameplateBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(255, 209, 102));
            SpeakerNameText.Text = "♥ JULES ♥";
            DialogueFrameBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(255, 107, 157));
        }
        else
        {
            SpeakerNameplateBorder.Background = new SolidColorBrush(Color.FromRgb(72, 38, 110));
            SpeakerNameplateBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(76, 201, 240));
            SpeakerNameText.Text = "✦ NARRATION ✦";
            DialogueFrameBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(255, 107, 157));
        }
    }

    private void UpdateHud()
    {
        HudDateTitleText.Text = $"📍 {_currentScenarioData.DateTitle}";
        HudPlayerInfoText.Text = $"{_player.Name} ({_player.Age} ans, {_player.Gender})";

        var (filled, empty) = BuildHeartsStrings(_player.Affection);
        HudHeartsFilledText.Text = filled;
        HudHeartsEmptyText.Text = empty;
        HudAffectionPercentText.Text = $"{_player.Affection}%";
        HudAffectionStatusText.Text = ScenarioManager.GetStatusAffection(_player.Affection);
    }

    private static (string filled, string empty) BuildHeartsStrings(int affection)
    {
        int total = 10;
        int filledCount = Math.Clamp((int)Math.Round((affection / 100.0) * total), 0, total);
        return (new string('♥', filledCount), new string('♡', total - filledCount));
    }

    private void FlashAutoSaveIndicator()
    {
        var anim = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(1400) };
        anim.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromPercent(0.10)));
        anim.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromPercent(0.65)));
        anim.KeyFrames.Add(new LinearDoubleKeyFrame(0.0, KeyTime.FromPercent(1.0)));
        AutoSaveBadge.BeginAnimation(OpacityProperty, anim);
    }

    // =========================================================================
    // ÉCRAN 4 : TABLEAU RÉCAPITULATIF DE FIN DE RENDEZ-VOUS
    // =========================================================================

    private void ShowDateRecapScreen()
    {
        HideAllScreens();
        HomeMenuTopButton.Visibility = Visibility.Visible;

        RecapHeaderTitleText.Text = $"♥ RÉCAPITULATIF : {_currentScenarioData.DateTitle.ToUpperInvariant()} ♥";
        RecapChoicesListPanel.Children.Clear();

        if (_choiceHistory.Count == 0)
        {
            RecapChoicesListPanel.Children.Add(new TextBlock
            {
                Text = "  (Aucun choix spécifique enregistré durant cette partie du rendez-vous)",
                FontFamily = (FontFamily)FindResource("PixelFont"),
                FontSize = 14,
                Foreground = Brushes.LightGray,
                Margin = new Thickness(0, 6, 0, 6)
            });
        }
        else
        {
            foreach (var rec in _choiceHistory)
            {
                string tag;
                string deltaStr;
                Color badgeBg;
                Color badgeBorder;

                if (rec.EstBonChoix)
                {
                    tag = "✓ BON CHOIX";
                    deltaStr = $"+{rec.AffectionChange}% ♥";
                    badgeBg = Color.FromRgb(22, 62, 46);
                    badgeBorder = Color.FromRgb(82, 183, 136);
                }
                else if (rec.EstMauvaisChoix)
                {
                    tag = "✗ MAUVAIS CHOIX";
                    deltaStr = $"{rec.AffectionChange}% 💔";
                    badgeBg = Color.FromRgb(78, 16, 34);
                    badgeBorder = Color.FromRgb(255, 77, 109);
                }
                else
                {
                    tag = "~ NEUTRE";
                    deltaStr = "0%";
                    badgeBg = Color.FromRgb(45, 36, 62);
                    badgeBorder = Color.FromRgb(141, 153, 174);
                }

                var rowBorder = new Border
                {
                    Background = new SolidColorBrush(badgeBg),
                    BorderBrush = new SolidColorBrush(badgeBorder),
                    BorderThickness = new Thickness(2),
                    Padding = new Thickness(12, 8, 12, 8),
                    Margin = new Thickness(0, 0, 0, 8)
                };

                var dock = new DockPanel();
                var deltaText = new TextBlock
                {
                    Text = deltaStr,
                    FontFamily = (FontFamily)FindResource("PixelFont"),
                    FontSize = 15,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(badgeBorder),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(12, 0, 0, 0)
                };
                DockPanel.SetDock(deltaText, Dock.Right);
                dock.Children.Add(deltaText);

                var choiceLabel = new TextBlock
                {
                    Text = $"[{tag}] \"{ScenarioManager.RemplacerVariables(rec.ChoiceText, _player)}\"",
                    FontFamily = (FontFamily)FindResource("PixelFont"),
                    FontSize = 14,
                    Foreground = Brushes.White,
                    TextWrapping = TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center
                };
                dock.Children.Add(choiceLabel);

                rowBorder.Child = dock;
                RecapChoicesListPanel.Children.Add(rowBorder);
            }
        }

        int delta = _player.Affection - _dateAffectionStart;
        int bons = _choiceHistory.Count(c => c.EstBonChoix);
        int mauvais = _choiceHistory.Count(c => c.EstMauvaisChoix);
        string sign = delta >= 0 ? "+" : "";

        RecapDeltaSummaryText.Text = $"Bilan du rendez-vous : {sign}{delta}% d'amour ({bons} bon(s) choix, {mauvais} mauvais choix)";

        var (filled, empty) = BuildHeartsStrings(_player.Affection);
        RecapGaugeLineText.Text = $"Jauge d'Amour : [ {filled}{empty} ] {_player.Affection}% ({ScenarioManager.GetStatusAffection(_player.Affection)})";
        RecapJulesCommentText.Text = ScenarioManager.GetRecapComment(delta);

        bool isFinalPoliceTwist = string.IsNullOrWhiteSpace(_pendingNextScenarioFile);
        if (isFinalPoliceTwist && _currentScenarioFile.Contains("maison", StringComparison.OrdinalIgnoreCase))
        {
            SetJulesSprite(RecapJulesImage, "jules_arrested");
            RecapJulesCommentText.Text = "🚨 Cible appréhendée en flagrant délit ! Prêt pour le rapport officiel du commissariat !";
            RecapNextButton.Content = "🚨 OUVRIR LE RAPPORT DE LA POLICE NATIONALE ▶";
        }
        else if (isFinalPoliceTwist)
        {
            SetJulesSprite(RecapJulesImage, delta >= 0 ? "jules_blush" : "jules_sad");
            RecapNextButton.Content = "★ VOIR LE GÉNÉRIQUE DE FIN ▶";
        }
        else
        {
            SetJulesSprite(RecapJulesImage, delta > 0 ? "jules_blush" : (delta < 0 ? "jules_sad" : "jules_smile"));
            RecapNextButton.Content = "🌸 PASSER AU PROCHAIN LIEU ▶";

            // Sauvegarder déjà le passage au prochain scénario (comme dans ScenarioManager.cs)
            _player.CurrentScenario = _pendingNextScenarioFile!;
            _player.CurrentSituationId = "1";
            SaveManager.Save(_player);
        }

        RecapScreenPanel.Visibility = Visibility.Visible;
    }

    private void RecapNextButton_Click(object sender, RoutedEventArgs e)
    {
        RetroAudioEngine.PlayClick();

        if (!string.IsNullOrWhiteSpace(_pendingNextScenarioFile))
        {
            HideAllScreens();
            GameplayScreenPanel.Visibility = Visibility.Visible;
            LoadDateFile(_pendingNextScenarioFile!, "1", showIntroModal: true, isResuming: false);
        }
        else
        {
            _player.EstJeuTermine = true;
            SaveManager.Save(_player);
            ShowPoliceCreditsScreen();
        }
    }

    // =========================================================================
    // ÉCRAN 5 : RAPPORT D'ENQUÊTE & GÉNÉRIQUE POLICE NATIONALE
    // =========================================================================

    private void ShowPoliceCreditsScreen()
    {
        HideAllScreens();
        HomeMenuTopButton.Visibility = Visibility.Visible;

        SetBackground("bg_maison_police.jpg");
        SetJulesSprite(PoliceMugshotImage, "jules_arrested");
        SetParticleMode(ParticleMode.PoliceRaid);
        RetroAudioEngine.PlayBgm(BgmTrack.PoliceRaid);
        RetroAudioEngine.PlayPoliceSiren();

        PoliceAgentLineText.Text = $"Agent sous couverture : Capitaine {_player.Name}";
        PoliceProfileLineText.Text = $"Profil utilisé        : {_player.Gender}, {_player.Age} ans";
        PoliceScoreLineText.Text = $"Taux d'Amour Infiltré : {_player.Affection}% ({ScenarioManager.GetStatusAffection(_player.Affection)})";

        PoliceCreditsPanel.Visibility = Visibility.Visible;
    }

    private void ReplayAdventureFromPolice_Click(object sender, RoutedEventArgs e)
    {
        RetroAudioEngine.PlayClick();
        _player.CurrentScenario = "situation_parc.txt";
        _player.CurrentSituationId = "1";
        _player.CurrentDateTitle = "Le Date au Parc";
        _player.Affection = 20;
        _player.EstJeuTermine = false;
        SaveManager.Save(_player);

        StartScenarioSession(_player, isResumeMidGame: false);
    }

    // =========================================================================
    // CONTRÔLES GLOBAUX & RACCOURCIS CLAVIER (1-3, ESPACE, ENTRÉE, F11, M)
    // =========================================================================

    private void AudioToggleTopButton_Click(object sender, RoutedEventArgs e)
    {
        ToggleAudioMute();
    }

    private void ToggleAudioMute()
    {
        RetroAudioEngine.IsMuted = !RetroAudioEngine.IsMuted;
        AudioToggleTopButton.Content = RetroAudioEngine.IsMuted ? "🔇 SON: OFF" : "🔊 SON: ON";
    }

    private void FullscreenTopButton_Click(object sender, RoutedEventArgs e)
    {
        ToggleFullscreen();
    }

    private void ToggleFullscreen()
    {
        if (!_isFullscreen)
        {
            _prevWindowState = WindowState;
            _prevWindowStyle = WindowStyle;
            WindowStyle = WindowStyle.None;
            WindowState = WindowState.Maximized;
            _isFullscreen = true;
            FullscreenTopButton.Content = "❐ FENÊTRE";
        }
        else
        {
            WindowStyle = _prevWindowStyle;
            WindowState = _prevWindowState;
            _isFullscreen = false;
            FullscreenTopButton.Content = "⛶ F11";
        }
    }

    private void BackToTitleButton_Click(object sender, RoutedEventArgs e)
    {
        RetroAudioEngine.PlayClick();
        ShowTitleScreen();
    }

    private void QuitButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F11)
        {
            ToggleFullscreen();
            e.Handled = true;
            return;
        }

        // Ne pas intercepter la frappe si le joueur tape son nom ou son âge
        if (Keyboard.FocusedElement is TextBox)
        {
            if (e.Key == Key.Enter && CreationScreenPanel.Visibility == Visibility.Visible)
            {
                ValidateCreation_Click(this, new RoutedEventArgs());
                e.Handled = true;
            }
            return;
        }

        if (e.Key == Key.M)
        {
            ToggleAudioMute();
            e.Handled = true;
            return;
        }

        if (GameplayScreenPanel.Visibility == Visibility.Visible)
        {
            // Sélection rapide des choix au clavier (1..9 ou Pavé numérique)
            if (ChoicesOverlayPanel.Visibility == Visibility.Visible && _currentSituation != null)
            {
                int? num = e.Key switch
                {
                    Key.D1 or Key.NumPad1 => 1,
                    Key.D2 or Key.NumPad2 => 2,
                    Key.D3 or Key.NumPad3 => 3,
                    Key.D4 or Key.NumPad4 => 4,
                    Key.D5 or Key.NumPad5 => 5,
                    _ => null
                };

                if (num.HasValue)
                {
                    var chosen = _currentSituation.Choices.FirstOrDefault(c => c.Number == num.Value);
                    if (chosen != null)
                    {
                        SelectChoice(chosen);
                        e.Handled = true;
                        return;
                    }
                }
            }

            if (e.Key is Key.Space or Key.Enter)
            {
                AdvanceDialogueOrStep();
                e.Handled = true;
            }
        }
        else if (RecapScreenPanel.Visibility == Visibility.Visible && e.Key is Key.Space or Key.Enter)
        {
            RecapNextButton_Click(this, new RoutedEventArgs());
            e.Handled = true;
        }
    }
}
