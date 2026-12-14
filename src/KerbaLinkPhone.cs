using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using KSP.UI.Screens;
using UnityEngine;

namespace KerbaLink
{
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class KerbaLinkPhone : MonoBehaviour
    {
        private enum AppScreen { Home, Camera, Gallery, Social, Chat, Network, AI, News, TikTok }

        private ApplicationLauncherButton _appButton;
        private bool _targetOpen;
        private float _slideProgress;
        private bool _hideForPhoto;
        private AppScreen _currentScreen = AppScreen.Home;

        private float _phoneX;
        private float _phoneY;
        private const float PhoneW = 315f;
        private const float PhoneH = 620f;

        private NetworkStatus _netStatus;
        private float _nextNetCheck;
        private float _nextSocialTick;
        private float _nextNpcPostTime;

        private readonly List<Texture2D> _galleryPhotos = new List<Texture2D>();
        private readonly List<string> _galleryMeta = new List<string>();
        private readonly List<SocialPost> _feed = new List<SocialPost>();
        private readonly List<NewsArticle> _news = new List<NewsArticle>();
        private List<KerbaClip> _clips = new List<KerbaClip>();
        private int _clipIndex;

        private Vessel.Situations _lastSituation = Vessel.Situations.PRELAUNCH;
        private string _lastBodyName = "";

        private Vector2 _scrollSocial;
        private Vector2 _scrollGallery;
        private Vector2 _scrollNews;
        private Vector2 _scrollAi;

        private string _draftCaption = "Прямой эфир с орбиты!";
        private int _selectedPhotoIndex = -1;
        private string _aiInput = "Как орбита?";
        private readonly List<string> _aiHistory = new List<string>();

        private string _toastText = "";
        private float _toastTimer;

        private GUIStyle _titleStyle;
        private GUIStyle _subStyle;
        private GUIStyle _cardTitleStyle;
        private GUIStyle _bodyStyle;
        private GUIStyle _btnStyle;
        private bool _stylesReady;

        private void Start()
        {
            _phoneX = Screen.width - PhoneW - 32f;
            _phoneY = Screen.height - PhoneH - 45f;

            GameEvents.onGUIApplicationLauncherReady.Add(AddToolbarButton);
            GameEvents.onCrash.Add(OnVesselCrashEvent);
            GameEvents.onStageSeparation.Add(OnStageEvent);

            _clips = KerbaAppsData.GetDefaultClips();
            SeedInitialContent();
            _netStatus = KerbaLinkNetwork.EvaluateConnection(FlightGlobals.ActiveVessel);
            _nextNpcPostTime = Time.unscaledTime + 25f;
        }

        private void OnDestroy()
        {
            GameEvents.onGUIApplicationLauncherReady.Remove(AddToolbarButton);
            GameEvents.onCrash.Remove(OnVesselCrashEvent);
            GameEvents.onStageSeparation.Remove(OnStageEvent);
            if (_appButton != null && ApplicationLauncher.Instance != null)
                ApplicationLauncher.Instance.RemoveModApplication(_appButton);
        }

        private void AddToolbarButton()
        {
            if (_appButton != null || ApplicationLauncher.Instance == null) return;
            Texture2D icon = TextureHelper.GetAppIcon(new Color(0.15f, 0.55f, 0.95f), new Color(0.05f, 0.25f, 0.65f), "net");
            _appButton = ApplicationLauncher.Instance.AddModApplication(
                () => SetPhoneOpen(true),
                () => SetPhoneOpen(false),
                null, null, null, null,
                ApplicationLauncher.AppScenes.FLIGHT | ApplicationLauncher.AppScenes.MAPVIEW,
                icon
            );
        }

        private void SetPhoneOpen(bool open)
        {
            if (_targetOpen == open) return;
            _targetOpen = open;
            SoundHelper.PlayClick();
            if (_appButton != null)
            {
                if (open) _appButton.SetTrue(false);
                else _appButton.SetFalse(false);
            }
        }

        private void SeedInitialContent()
        {
            _feed.Add(new SocialPost
            {
                Author = "@jeb_boosters",
                LocationInfo = "Низкая орбита Кербина • 80 км",
                Caption = "KerbaLink OS 2.0 запущена! Теперь все посты, лайки и новости приходят прямо в полёте.",
                Likes = 18,
                TargetLikes = 54,
                Comments = { "@val_orbit: Отличная связь, Джеб!" }
            });

            _news.Add(new NewsArticle
            {
                TimeStr = DateTime.Now.ToString("HH:mm"),
                Tag = "ЦУП • СВОДКА",
                Headline = "Спутниковая сеть KerbaLink введена в эксплуатацию",
                Summary = "Инженеры ЦУП подтвердили стабильную передачу данных, фото и телеметрии через ретрансляторы X1."
            });

            _aiHistory.Add("KerbaAI: Привет! Я бортовой ИИ KerbaLink. Спроси меня про орбиту, связь или топливо.");
        }

        private void OnVesselCrashEvent(EventReport report)
        {
            AddNews("ПРОИСШЕСТВИЕ", "Внештатная ситуация на борту!", $"Зафиксировано повреждение элемента: {report.sender}.");
        }

        private void OnStageEvent(EventReport report)
        {
            AddNews("ТЕЛЕМЕТРИЯ", "Успешное разделение ступеней", "Ступень штатно отделилась согласно циклограмме полёта.");
        }

        private void AddNews(string tag, string headline, string summary)
        {
            _news.Insert(0, new NewsArticle
            {
                TimeStr = DateTime.Now.ToString("HH:mm"),
                Tag = tag,
                Headline = headline,
                Summary = summary
            });
            if (_news.Count > 25) _news.RemoveAt(_news.Count - 1);
            if (_targetOpen)
            {
                ShowToast($"📰 Новость: {headline}");
                SoundHelper.PlayNotify();
            }
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.P) && GUIUtility.keyboardControl == 0)
                SetPhoneOpen(!_targetOpen);

            float target = _targetOpen ? 1f : 0f;
            _slideProgress = Mathf.MoveTowards(_slideProgress, target, Time.unscaledDeltaTime * 5.5f);

            if (Time.unscaledTime >= _nextNetCheck)
            {
                bool wasConnected = _netStatus.IsConnected;
                _netStatus = KerbaLinkNetwork.EvaluateConnection(FlightGlobals.ActiveVessel);
                if (!wasConnected && _netStatus.IsConnected && _targetOpen)
                {
                    ShowToast($"📡 Подключено: {_netStatus.SignalLabel}");
                    SoundHelper.PlayNotify();
                }
                _nextNetCheck = Time.unscaledTime + 1.5f;
                CheckFlightEvents();
            }

            if (Time.unscaledTime >= _nextSocialTick)
            {
                _nextSocialTick = Time.unscaledTime + 1.8f;
                UpdateLiveSocialFeed();
            }

            if (_netStatus.IsConnected && Time.unscaledTime >= _nextNpcPostTime)
            {
                _nextNpcPostTime = Time.unscaledTime + UnityEngine.Random.Range(45f, 90f);
                SocialPost npcPost = KerbaAppsData.CreateRandomNpcPost();
                _feed.Insert(0, npcPost);
                if (_feed.Count > 30) _feed.RemoveAt(_feed.Count - 1);
                if (_targetOpen)
                {
                    ShowToast($"Новый пост от {npcPost.Author}");
                    SoundHelper.PlayNotify();
                }
            }

            if (_toastTimer > 0f)
                _toastTimer -= Time.unscaledDeltaTime;
        }

        private void CheckFlightEvents()
        {
            Vessel v = FlightGlobals.ActiveVessel;
            if (v == null) return;

            string body = v.mainBody != null ? v.mainBody.displayName.Replace("^N", "") : "";
            if (!string.IsNullOrEmpty(body) && body != _lastBodyName)
            {
                if (!string.IsNullOrEmpty(_lastBodyName))
                    AddNews("НАВИГАЦИЯ", $"Вход в сферу тяготения: {body}", $"Аппарат «{v.vesselName}» перешёл на орбитальную траекторию у тела {body}.");
                _lastBodyName = body;
            }

            if (v.situation != _lastSituation)
            {
                if (v.situation == Vessel.Situations.ORBITING)
                    AddNews("ОРБИТА", $"Выход на стабильную орбиту ({body})", $"Аппарат «{v.vesselName}» успешно закрепился на орбите.");
                else if (v.situation == Vessel.Situations.LANDED && _lastSituation == Vessel.Situations.FLYING)
                    AddNews("ПОСАДКА", $"Мягкая посадка на {body}", $"Экипаж «{v.vesselName}» успешно завершил касание поверхности.");
                _lastSituation = v.situation;
            }
        }

        private void UpdateLiveSocialFeed()
        {
            for (int i = 0; i < _feed.Count; i++)
            {
                SocialPost p = _feed[i];
                if (p.Likes < p.TargetLikes)
                {
                    p.Likes += UnityEngine.Random.Range(1, 4);
                    if (p.Likes > p.TargetLikes) p.Likes = p.TargetLikes;
                }

                if (!string.IsNullOrEmpty(p.PendingComment))
                {
                    p.CommentDelay -= 1.8f;
                    if (p.CommentDelay <= 0f)
                    {
                        p.Comments.Add(p.PendingComment);
                        if (_targetOpen)
                        {
                            ShowToast($"💬 Новый комментарий в KerbaGram");
                            SoundHelper.PlayNotify();
                        }
                        p.PendingComment = null;
                    }
                }
            }
        }
        private void InitStyles()
        {
            if (_stylesReady) return;
            _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            _subStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, normal = { textColor = new Color(0.76f, 0.85f, 0.96f) } };
            _cardTitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.42f, 0.85f, 1f) } };
            _bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true, normal = { textColor = new Color(0.94f, 0.96f, 0.99f) } };
            _btnStyle = new GUIStyle(GUI.skin.button) { fontSize = 12, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            _stylesReady = true;
        }

        private void OnGUI()
        {
            if (_slideProgress <= 0.01f || _hideForPhoto) return;
            InitStyles();

            float eased = 1f - Mathf.Pow(1f - _slideProgress, 3f);
            float animatedY = Mathf.Lerp(Screen.height + 20f, _phoneY, eased);
            Rect winRect = new Rect(_phoneX, animatedY, PhoneW, PhoneH);

            GUI.backgroundColor = Color.clear;
            Rect dragged = GUI.Window(948272, winRect, DrawPhoneWindow, GUIContent.none, GUIStyle.none);
            if (_slideProgress >= 0.99f)
            {
                _phoneX = Mathf.Clamp(dragged.x, 0f, Screen.width - PhoneW);
                _phoneY = Mathf.Clamp(dragged.y, 0f, Screen.height - PhoneH);
            }
        }

        private void DrawPhoneWindow(int id)
        {
            GUI.DrawTexture(new Rect(0, 0, PhoneW, PhoneH), TextureHelper.GetRoundedRect((int)PhoneW, (int)PhoneH, 34, new Color(0.05f, 0.06f, 0.09f, 1f), new Color(0.30f, 0.36f, 0.48f, 1f), 3));
            GUI.DrawTexture(new Rect(10, 10, PhoneW - 20, PhoneH - 20), TextureHelper.GetGradientPhoneWallpaper((int)PhoneW - 20, (int)PhoneH - 20, 26));

            DrawStatusBar();
            DrawTopNavBar();

            GUILayout.BeginArea(new Rect(18, 76, PhoneW - 36, PhoneH - 118));
            switch (_currentScreen)
            {
                case AppScreen.Home: DrawHomeScreen(); break;
                case AppScreen.Camera: DrawCameraScreen(); break;
                case AppScreen.Gallery: DrawGalleryScreen(); break;
                case AppScreen.Social: DrawSocialScreen(); break;
                case AppScreen.Network: DrawNetworkScreen(); break;
                case AppScreen.Chat: DrawChatScreen(); break;
                case AppScreen.AI: DrawAiScreen(); break;
                case AppScreen.News: DrawNewsScreen(); break;
                case AppScreen.TikTok: DrawTikTokScreen(); break;
            }
            GUILayout.EndArea();

            if (_toastTimer > 0f)
            {
                GUI.DrawTexture(new Rect(24, PhoneH - 80, PhoneW - 48, 30), TextureHelper.GetRoundedRect((int)PhoneW - 48, 30, 12, new Color(0.05f, 0.08f, 0.14f, 0.95f), new Color(0.3f, 0.78f, 1f, 0.85f), 1));
                GUI.Label(new Rect(30, PhoneH - 78, PhoneW - 60, 26), _toastText, new GUIStyle(_subStyle) { alignment = TextAnchor.MiddleCenter });
            }

            GUI.DrawTexture(new Rect((PhoneW - 104f) * 0.5f, PhoneH - 20f, 104f, 5f), TextureHelper.GetRoundedRect(104, 5, 3, new Color(1f, 1f, 1f, 0.78f), Color.clear));
            if (GUI.Button(new Rect(60f, PhoneH - 34f, PhoneW - 120f, 24f), GUIContent.none, GUIStyle.none))
            {
                SoundHelper.PlayClick();
                if (_currentScreen != AppScreen.Home) _currentScreen = AppScreen.Home;
                else SetPhoneOpen(false);
            }

            GUI.DragWindow(new Rect(0, 0, PhoneW, 42));
        }

        private void DrawStatusBar()
        {
            GUI.DrawTexture(new Rect((PhoneW - 94f) * 0.5f, 16f, 94f, 20f), TextureHelper.GetRoundedRect(94, 20, 10, Color.black, new Color(1f, 1f, 1f, 0.15f), 1));
            GUI.Label(new Rect(24, 17, 55, 20), DateTime.Now.ToString("HH:mm"), new GUIStyle(_subStyle) { fontStyle = FontStyle.Bold, normal = { textColor = Color.white } });

            Color sigCol = _netStatus.IsConnected ? new Color(0.3f, 0.95f, 0.55f) : new Color(1f, 0.38f, 0.38f);
            GUI.Label(new Rect(PhoneW - 112, 17, 88, 20), _netStatus.SignalLabel, new GUIStyle(_subStyle) { alignment = TextAnchor.MiddleRight, fontStyle = FontStyle.Bold, normal = { textColor = sigCol } });
        }

        private void DrawTopNavBar()
        {
            if (_currentScreen != AppScreen.Home)
            {
                if (GUI.Button(new Rect(20, 44, 76, 24), "< Назад", _btnStyle))
                {
                    SoundHelper.PlayClick();
                    _currentScreen = AppScreen.Home;
                }
            }
            if (GUI.Button(new Rect(PhoneW - 52, 44, 32, 24), "✕", _btnStyle))
            {
                SetPhoneOpen(false);
            }
        }
        private void DrawHomeScreen()
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("KerbaLink OS 2.0", _titleStyle);
            GUILayout.Label(_netStatus.IsConnected
                ? $"Сеть: {_netStatus.SignalLabel} • Пинг {_netStatus.PingMs} мс\nШлюз: {_netStatus.ActiveSatelliteName}"
                : $"Нет спутниковой связи\nШлюзов на орбите: {_netStatus.TotalSatellitesInOrbit}", _subStyle);
            GUILayout.EndVertical();

            GUILayout.Space(14);
            GUILayout.BeginHorizontal();
            DrawAppTile("Камера", TextureHelper.GetAppIcon(new Color(0.26f, 0.30f, 0.38f), new Color(0.12f, 0.14f, 0.19f), "camera"), AppScreen.Camera);
            GUILayout.FlexibleSpace();
            DrawAppTile("Галерея", TextureHelper.GetAppIcon(new Color(0.95f, 0.52f, 0.15f), new Color(0.88f, 0.22f, 0.48f), "gallery"), AppScreen.Gallery);
            GUILayout.FlexibleSpace();
            DrawAppTile("KerbaGram", TextureHelper.GetAppIcon(new Color(0.86f, 0.18f, 0.60f), new Color(0.45f, 0.18f, 0.92f), "social"), AppScreen.Social);
            GUILayout.EndHorizontal();

            GUILayout.Space(12);
            GUILayout.BeginHorizontal();
            DrawAppTile("KerbaTok", TextureHelper.GetAppIcon(new Color(0.10f, 0.10f, 0.14f), new Color(0.88f, 0.15f, 0.42f), "tiktok"), AppScreen.TikTok);
            GUILayout.FlexibleSpace();
            DrawAppTile("Новости", TextureHelper.GetAppIcon(new Color(0.92f, 0.28f, 0.22f), new Color(0.65f, 0.12f, 0.12f), "news"), AppScreen.News);
            GUILayout.FlexibleSpace();
            DrawAppTile("KerbaAI", TextureHelper.GetAppIcon(new Color(0.15f, 0.80f, 0.85f), new Color(0.25f, 0.30f, 0.90f), "ai"), AppScreen.AI);
            GUILayout.EndHorizontal();

            GUILayout.Space(12);
            GUILayout.BeginHorizontal();
            DrawAppTile("Сеть", TextureHelper.GetAppIcon(new Color(0.12f, 0.72f, 0.96f), new Color(0.08f, 0.35f, 0.85f), "net"), AppScreen.Network);
            GUILayout.FlexibleSpace();
            DrawAppTile("K-Chat", TextureHelper.GetAppIcon(new Color(0.18f, 0.80f, 0.45f), new Color(0.08f, 0.52f, 0.30f), "chat"), AppScreen.Chat);
            GUILayout.FlexibleSpace();
            GUILayout.Space(68);
            GUILayout.EndHorizontal();
        }

        private void DrawAppTile(string label, Texture2D icon, AppScreen target)
        {
            GUILayout.BeginVertical(GUILayout.Width(68));
            if (GUILayout.Button(icon, GUIStyle.none, GUILayout.Width(58), GUILayout.Height(58)))
            {
                SoundHelper.PlayClick();
                _currentScreen = target;
            }
            GUILayout.Label(label, new GUIStyle(_subStyle) { alignment = TextAnchor.UpperCenter, normal = { textColor = Color.white } }, GUILayout.Width(64));
            GUILayout.EndVertical();
        }

        private void DrawCameraScreen()
        {
            GUILayout.Label("Орбитальная камера", _titleStyle);
            Vessel v = FlightGlobals.ActiveVessel;
            string body = v != null && v.mainBody != null ? v.mainBody.displayName.Replace("^N", "") : "Космос";
            double alt = v != null ? Math.Round(v.altitude / 1000.0, 1) : 0;

            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label($"Планета: {body}\nВысота: {alt} км", _bodyStyle);
            GUILayout.EndVertical();
            GUILayout.Space(12);

            if (GUILayout.Button("Сделать снимок", _btnStyle, GUILayout.Height(38)))
                StartCoroutine(TakePhotoRoutine(body, alt));
            GUILayout.Space(8);
            if (GUILayout.Button($"Галерея ({_galleryPhotos.Count})", _btnStyle, GUILayout.Height(34)))
                _currentScreen = AppScreen.Gallery;
        }

        private IEnumerator TakePhotoRoutine(string body, double alt)
        {
            SoundHelper.PlayShutter();
            _hideForPhoto = true;
            yield return new WaitForEndOfFrame();

            Texture2D tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
            tex.Apply();

            string dir = Path.Combine(KSPUtil.ApplicationRootPath, "GameData", "KerbaLink", "Photos");
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, $"photo_{DateTime.Now:yyyyMMdd_HHmmss}.png"), tex.EncodeToPNG());

            _galleryPhotos.Insert(0, tex);
            _galleryMeta.Insert(0, $"{body} • {alt} км ({DateTime.Now:HH:mm})");
            _selectedPhotoIndex = 0;
            _hideForPhoto = false;
            ShowToast("Снимок сохранён!");
        }

        private void DrawGalleryScreen()
        {
            GUILayout.Label($"Галерея ({_galleryPhotos.Count})", _titleStyle);
            if (_galleryPhotos.Count == 0)
            {
                GUILayout.Label("Снимков пока нет. Откройте «Камеру».", _bodyStyle);
                return;
            }
            _scrollGallery = GUILayout.BeginScrollView(_scrollGallery);
            for (int i = 0; i < _galleryPhotos.Count; i++)
            {
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Box(_galleryPhotos[i], GUIStyle.none, GUILayout.Width(246), GUILayout.Height(138));
                GUILayout.Label(_galleryMeta[i], _subStyle);
                if (GUILayout.Button("Выложить в KerbaGram", _btnStyle, GUILayout.Height(28)))
                {
                    SoundHelper.PlayClick();
                    _selectedPhotoIndex = i;
                    _currentScreen = AppScreen.Social;
                }
                GUILayout.EndVertical();
            }
            GUILayout.EndScrollView();
        }
        private void DrawSocialScreen()
        {
            GUILayout.Label("KerbaGram", _titleStyle);
            if (!_netStatus.IsConnected)
            {
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label("Нет подключения к KerbaLink", _cardTitleStyle);
                GUILayout.Label("Лента и посты работают только при связи через спутник KerbaLink X1 или KSC Wi-Fi.", _bodyStyle);
                GUILayout.EndVertical();
                return;
            }

            if (_selectedPhotoIndex >= 0 && _selectedPhotoIndex < _galleryPhotos.Count)
            {
                GUILayout.BeginVertical(GUI.skin.box);
                _draftCaption = GUILayout.TextField(_draftCaption, 120);
                if (GUILayout.Button("Опубликовать фото", _btnStyle, GUILayout.Height(28)))
                    PublishPhoto();
                GUILayout.EndVertical();
            }

            _scrollSocial = GUILayout.BeginScrollView(_scrollSocial);
            foreach (SocialPost post in _feed)
            {
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label($"{post.Author} • {post.LocationInfo}", _cardTitleStyle);
                if (post.Photo != null)
                    GUILayout.Box(post.Photo, GUIStyle.none, GUILayout.Width(246), GUILayout.Height(138));
                GUILayout.Label(post.Caption, _bodyStyle);

                if (GUILayout.Button(post.LikedByMe ? $"♥ {post.Likes}" : $"♡ {post.Likes}", _btnStyle, GUILayout.Width(76), GUILayout.Height(24)))
                {
                    SoundHelper.PlayClick();
                    post.LikedByMe = !post.LikedByMe;
                    post.Likes += post.LikedByMe ? 1 : -1;
                }
                foreach (string c in post.Comments)
                    GUILayout.Label(c, _subStyle);
                GUILayout.EndVertical();
                GUILayout.Space(6);
            }
            GUILayout.EndScrollView();
        }

        private void PublishPhoto()
        {
            string[] authors = { "Джебедайя", "Валентина", "Билл", "Боб" };
            string[] replies = { "Вот это ракурс!", "Сигнал через спутник держит отлично!", "В ЦУП все в восторге от кадра!", "Осторожнее с топливом на орбите!" };
            string pending = $"{authors[UnityEngine.Random.Range(0, authors.Length)]}: {replies[UnityEngine.Random.Range(0, replies.Length)]}";

            _feed.Insert(0, new SocialPost
            {
                Author = "@commander_ksp",
                LocationInfo = _galleryMeta[_selectedPhotoIndex],
                Caption = _draftCaption,
                Photo = _galleryPhotos[_selectedPhotoIndex],
                Likes = 1,
                TargetLikes = UnityEngine.Random.Range(24, 85),
                PendingComment = pending,
                CommentDelay = 5.5f
            });
            _selectedPhotoIndex = -1;
            SoundHelper.PlayNotify();
            ShowToast("Опубликовано! Лайки уже пошли...");
        }

        private void DrawTikTokScreen()
        {
            GUILayout.Label("KerbaTok • Клипы", _titleStyle);
            if (!_netStatus.IsConnected)
            {
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label("Нет интернета для загрузки видео", _bodyStyle);
                GUILayout.EndVertical();
                return;
            }

            KerbaClip clip = _clips[_clipIndex];
            GUILayout.BeginVertical(GUI.skin.box);
            GUI.DrawTexture(new Rect(14, 42, PhoneW - 64, 240), TextureHelper.GetRoundedRect((int)PhoneW - 64, 240, 16, clip.TopColor, clip.BottomColor, 4));
            GUILayout.Space(246);
            GUILayout.Label(clip.Author, _cardTitleStyle);
            GUILayout.Label(clip.Title, _titleStyle);
            GUILayout.Label(clip.Tagline, _subStyle);
            GUILayout.Space(8);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(clip.Liked ? $"♥ {clip.Likes}" : $"♡ {clip.Likes}", _btnStyle, GUILayout.Height(32)))
            {
                SoundHelper.PlayClick();
                clip.Liked = !clip.Liked;
                clip.Likes += clip.Liked ? 1 : -1;
            }
            if (GUILayout.Button("Следующий клип ⬇", _btnStyle, GUILayout.Height(32)))
            {
                SoundHelper.PlayClick();
                _clipIndex = (_clipIndex + 1) % _clips.Count;
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }

        private void DrawNewsScreen()
        {
            GUILayout.Label("📰 KSP News • Эфир", _titleStyle);
            _scrollNews = GUILayout.BeginScrollView(_scrollNews);
            foreach (NewsArticle item in _news)
            {
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label($"{item.TimeStr} • {item.Tag}", _cardTitleStyle);
                GUILayout.Label(item.Headline, _titleStyle);
                GUILayout.Label(item.Summary, _bodyStyle);
                GUILayout.EndVertical();
                GUILayout.Space(6);
            }
            GUILayout.EndScrollView();
        }

        private void DrawAiScreen()
        {
            GUILayout.Label("🤖 KerbaAI • Бортовой ИИ", _titleStyle);
            _scrollAi = GUILayout.BeginScrollView(_scrollAi, GUILayout.Height(340));
            foreach (string msg in _aiHistory)
            {
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label(msg, _bodyStyle);
                GUILayout.EndVertical();
            }
            GUILayout.EndScrollView();

            _aiInput = GUILayout.TextField(_aiInput, 100);
            if (GUILayout.Button("Спросить KerbaAI", _btnStyle, GUILayout.Height(32)))
            {
                SoundHelper.PlayClick();
                string answer = KerbaAppsData.AskKerbaAI(_aiInput, FlightGlobals.ActiveVessel, _netStatus);
                _aiHistory.Add($"Вы: {_aiInput}");
                _aiHistory.Add($"KerbaAI: {answer}");
                _aiInput = "";
            }
        }

        private void DrawNetworkScreen()
        {
            GUILayout.Label("Сеть KerbaLink", _titleStyle);
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label($"Статус: {(_netStatus.IsConnected ? "Подключено" : "Нет сигнала")}", _cardTitleStyle);
            GUILayout.Label($"Канал: {_netStatus.SignalLabel}\nРетранслятор: {_netStatus.ActiveSatelliteName}\nПинг: {(_netStatus.IsConnected ? _netStatus.PingMs + " мс" : "—")}\nСкорость: {_netStatus.SpeedMbps:F1} Мбит/с\nСпутников в системе: {_netStatus.TotalSatellitesInOrbit}", _bodyStyle);
            GUILayout.EndVertical();
        }

        private void DrawChatScreen()
        {
            GUILayout.Label("K-Chat", _titleStyle);
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("В разработке", _cardTitleStyle);
            GUILayout.Label("Личные сообщения экипажа и голосовая связь с ЦУП появятся в версии v0.3.0.", _bodyStyle);
            GUILayout.EndVertical();
        }

        private void ShowToast(string text)
        {
            _toastText = text;
            _toastTimer = 2.8f;
        }
    }
}
