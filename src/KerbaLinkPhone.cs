using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using KSP.UI.Screens;
using UnityEngine;

namespace KerbaLink
{
    public class SocialPost
    {
        public string Author;
        public string LocationInfo;
        public string Caption;
        public Texture2D Photo;
        public int Likes;
        public bool LikedByMe;
        public List<string> Comments = new List<string>();
    }

    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class KerbaLinkPhone : MonoBehaviour
    {
        private enum AppScreen { Home, Camera, Gallery, Social, Chat, Network }

        private ApplicationLauncherButton _appButton;
        private bool _isOpen;
        private bool _hideForPhoto;
        private AppScreen _currentScreen = AppScreen.Home;

        private Rect _phoneRect = new Rect(Screen.width - 335f, Screen.height - 635f, 305f, 600f);
        private NetworkStatus _netStatus;
        private float _nextNetCheck;

        private readonly List<Texture2D> _galleryPhotos = new List<Texture2D>();
        private readonly List<string> _galleryMeta = new List<string>();
        private readonly List<SocialPost> _feed = new List<SocialPost>();

        private Vector2 _scrollSocial;
        private Vector2 _scrollGallery;
        private string _draftCaption = "Вид с орбиты просто космос!";
        private int _selectedPhotoIndex = -1;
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
            GameEvents.onGUIApplicationLauncherReady.Add(AddToolbarButton);
            SeedInitialPosts();
            _netStatus = KerbaLinkNetwork.EvaluateConnection(FlightGlobals.ActiveVessel);
        }

        private void OnDestroy()
        {
            GameEvents.onGUIApplicationLauncherReady.Remove(AddToolbarButton);
            if (_appButton != null && ApplicationLauncher.Instance != null)
                ApplicationLauncher.Instance.RemoveModApplication(_appButton);
        }

        private void AddToolbarButton()
        {
            if (_appButton != null || ApplicationLauncher.Instance == null) return;
            Texture2D icon = TextureHelper.GetAppIcon(new Color(0.15f, 0.55f, 0.95f), new Color(0.05f, 0.25f, 0.65f), "net");
            _appButton = ApplicationLauncher.Instance.AddModApplication(
                () => _isOpen = true,
                () => _isOpen = false,
                null, null, null, null,
                ApplicationLauncher.AppScenes.FLIGHT | ApplicationLauncher.AppScenes.MAPVIEW,
                icon
            );
        }

        private void SeedInitialPosts()
        {
            _feed.Add(new SocialPost
            {
                Author = "@jeb_kerman",
                LocationInfo = "Низкая орбита Кербина • 78 км",
                Caption = "Запустили первый шлюз KerbaLink X1! Пинг отличный, топливо почти кончилось, но это мелочи.",
                Photo = null,
                Likes = 42,
                Comments = { "Валентина: Опять без запаса дельты летал?", "Боб: Зато интернет теперь ловит!" }
            });
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.P) && !InputFieldFocused())
                _isOpen = !_isOpen;

            if (Time.unscaledTime >= _nextNetCheck)
            {
                _netStatus = KerbaLinkNetwork.EvaluateConnection(FlightGlobals.ActiveVessel);
                _nextNetCheck = Time.unscaledTime + 1.5f;
            }

            if (_toastTimer > 0f)
                _toastTimer -= Time.unscaledDeltaTime;
        }

        private bool InputFieldFocused() => GUIUtility.keyboardControl != 0;

        private void InitStyles()
        {
            if (_stylesReady) return;
            _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            _subStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, normal = { textColor = new Color(0.75f, 0.85f, 0.95f) } };
            _cardTitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.45f, 0.85f, 1f) } };
            _bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true, normal = { textColor = new Color(0.93f, 0.95f, 0.98f) } };
            _btnStyle = new GUIStyle(GUI.skin.button) { fontSize = 12, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            _stylesReady = true;
        }

        private void OnGUI()
        {
            if (!_isOpen || _hideForPhoto) return;
            InitStyles();

            GUI.backgroundColor = Color.clear;
            _phoneRect = GUI.Window(948271, _phoneRect, DrawPhoneWindow, GUIContent.none, GUIStyle.none);
            _phoneRect.x = Mathf.Clamp(_phoneRect.x, 0f, Screen.width - _phoneRect.width);
            _phoneRect.y = Mathf.Clamp(_phoneRect.y, 0f, Screen.height - _phoneRect.height);
        }
        private void DrawPhoneWindow(int id)
        {
            float w = _phoneRect.width;
            float h = _phoneRect.height;

            GUI.DrawTexture(new Rect(0, 0, w, h), TextureHelper.GetRoundedRect((int)w, (int)h, 34, new Color(0.05f, 0.06f, 0.08f, 1f), new Color(0.28f, 0.34f, 0.45f, 1f), 3));
            GUI.DrawTexture(new Rect(10, 10, w - 20, h - 20), TextureHelper.GetGradientPhoneWallpaper((int)w - 20, (int)h - 20, 26));

            DrawStatusBar(w);

            GUILayout.BeginArea(new Rect(20, 52, w - 40, h - 98));
            switch (_currentScreen)
            {
                case AppScreen.Home: DrawHomeScreen(); break;
                case AppScreen.Camera: DrawCameraScreen(); break;
                case AppScreen.Gallery: DrawGalleryScreen(); break;
                case AppScreen.Social: DrawSocialScreen(); break;
                case AppScreen.Network: DrawNetworkScreen(); break;
                case AppScreen.Chat: DrawChatScreen(); break;
            }
            GUILayout.EndArea();

            if (_toastTimer > 0f)
            {
                GUI.DrawTexture(new Rect(28, h - 82, w - 56, 30), TextureHelper.GetRoundedRect((int)w - 56, 30, 12, new Color(0.05f, 0.08f, 0.14f, 0.94f), new Color(0.3f, 0.75f, 1f, 0.8f), 1));
                GUI.Label(new Rect(34, h - 80, w - 68, 26), _toastText, new GUIStyle(_subStyle) { alignment = TextAnchor.MiddleCenter });
            }

            GUI.DrawTexture(new Rect((w - 104f) * 0.5f, h - 22f, 104f, 5f), TextureHelper.GetRoundedRect(104, 5, 3, new Color(1f, 1f, 1f, 0.78f), Color.clear));
            if (GUI.Button(new Rect(60f, h - 36f, w - 120f, 26f), GUIContent.none, GUIStyle.none))
            {
                if (_currentScreen != AppScreen.Home) _currentScreen = AppScreen.Home;
                else _isOpen = false;
            }

            GUI.DragWindow(new Rect(0, 0, w, 46));
        }

        private void DrawStatusBar(float w)
        {
            GUI.DrawTexture(new Rect((w - 94f) * 0.5f, 17f, 94f, 20f), TextureHelper.GetRoundedRect(94, 20, 10, Color.black, new Color(1f, 1f, 1f, 0.14f), 1));
            GUI.Label(new Rect(24, 18, 55, 20), DateTime.Now.ToString("HH:mm"), new GUIStyle(_subStyle) { fontStyle = FontStyle.Bold, normal = { textColor = Color.white } });

            Color sigCol = _netStatus.IsConnected ? new Color(0.3f, 0.95f, 0.55f) : new Color(1f, 0.38f, 0.38f);
            GUI.Label(new Rect(w - 110, 18, 86, 20), _netStatus.SignalLabel, new GUIStyle(_subStyle) { alignment = TextAnchor.MiddleRight, fontStyle = FontStyle.Bold, normal = { textColor = sigCol } });
        }

        private void DrawHomeScreen()
        {
            GUILayout.Space(6);
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("KerbaLink OS", _titleStyle);
            GUILayout.Label(_netStatus.IsConnected
                ? $"Сеть: {_netStatus.SignalLabel} • Пинг {_netStatus.PingMs} мс\nШлюз: {_netStatus.ActiveSatelliteName}"
                : $"Нет спутниковой связи\nШлюзов на орбите: {_netStatus.TotalSatellitesInOrbit}", _subStyle);
            GUILayout.EndVertical();

            GUILayout.Space(22);
            GUILayout.BeginHorizontal();
            DrawAppTile("Камера", TextureHelper.GetAppIcon(new Color(0.26f, 0.30f, 0.38f), new Color(0.12f, 0.14f, 0.19f), "camera"), AppScreen.Camera);
            GUILayout.FlexibleSpace();
            DrawAppTile("Галерея", TextureHelper.GetAppIcon(new Color(0.95f, 0.52f, 0.15f), new Color(0.88f, 0.22f, 0.48f), "gallery"), AppScreen.Gallery);
            GUILayout.FlexibleSpace();
            DrawAppTile("KerbaGram", TextureHelper.GetAppIcon(new Color(0.86f, 0.18f, 0.60f), new Color(0.45f, 0.18f, 0.92f), "social"), AppScreen.Social);
            GUILayout.EndHorizontal();

            GUILayout.Space(18);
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
            if (GUILayout.Button(icon, GUIStyle.none, GUILayout.Width(60), GUILayout.Height(60)))
                _currentScreen = target;
            GUILayout.Space(4);
            GUILayout.Label(label, new GUIStyle(_subStyle) { alignment = TextAnchor.UpperCenter, normal = { textColor = Color.white } }, GUILayout.Width(64));
            GUILayout.EndVertical();
        }

        private void DrawCameraScreen()
        {
            GUILayout.Label("Орбитальная камера", _titleStyle);
            GUILayout.Space(8);
            Vessel v = FlightGlobals.ActiveVessel;
            string body = v != null && v.mainBody != null ? v.mainBody.displayName.Replace("^N", "") : "Космос";
            double alt = v != null ? Math.Round(v.altitude / 1000.0, 1) : 0;

            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label($"Планета: {body}\nВысота: {alt} км", _bodyStyle);
            GUILayout.EndVertical();
            GUILayout.Space(16);

            if (GUILayout.Button("Сделать снимок", _btnStyle, GUILayout.Height(40)))
                StartCoroutine(TakePhotoRoutine(body, alt));
            GUILayout.Space(8);
            if (GUILayout.Button($"Открыть галерею ({_galleryPhotos.Count})", _btnStyle, GUILayout.Height(36)))
                _currentScreen = AppScreen.Gallery;
        }

        private IEnumerator TakePhotoRoutine(string body, double alt)
        {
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
            ShowToast("Снимок сохранён в Галерею!");
        }
        private void DrawGalleryScreen()
        {
            GUILayout.Label($"Галерея ({_galleryPhotos.Count})", _titleStyle);
            GUILayout.Space(6);
            if (_galleryPhotos.Count == 0)
            {
                GUILayout.Label("Снимков пока нет. Откройте «Камеру» и сделайте кадр.", _bodyStyle);
                return;
            }

            _scrollGallery = GUILayout.BeginScrollView(_scrollGallery);
            for (int i = 0; i < _galleryPhotos.Count; i++)
            {
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Box(_galleryPhotos[i], GUIStyle.none, GUILayout.Width(240), GUILayout.Height(135));
                GUILayout.Label(_galleryMeta[i], _subStyle);
                if (GUILayout.Button("Опубликовать в KerbaGram", _btnStyle, GUILayout.Height(30)))
                {
                    _selectedPhotoIndex = i;
                    _currentScreen = AppScreen.Social;
                }
                GUILayout.EndVertical();
                GUILayout.Space(8);
            }
            GUILayout.EndScrollView();
        }

        private void DrawSocialScreen()
        {
            GUILayout.Label("KerbaGram", _titleStyle);
            if (!_netStatus.IsConnected)
            {
                GUILayout.Space(12);
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label("Нет доступа к сети KerbaLink", _cardTitleStyle);
                GUILayout.Label("Лента и публикация фото работают только при наличии связи через спутник KerbaLink X1 или KSC Wi-Fi.", _bodyStyle);
                GUILayout.EndVertical();
                return;
            }

            if (_selectedPhotoIndex >= 0 && _selectedPhotoIndex < _galleryPhotos.Count)
            {
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label("Новый пост:", _cardTitleStyle);
                _draftCaption = GUILayout.TextField(_draftCaption, 120);
                if (GUILayout.Button("Выложить в ленту", _btnStyle, GUILayout.Height(30)))
                    PublishSelectedPhoto();
                GUILayout.EndVertical();
                GUILayout.Space(6);
            }

            _scrollSocial = GUILayout.BeginScrollView(_scrollSocial);
            foreach (SocialPost post in _feed)
            {
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label($"{post.Author} • {post.LocationInfo}", _cardTitleStyle);
                if (post.Photo != null)
                    GUILayout.Box(post.Photo, GUIStyle.none, GUILayout.Width(240), GUILayout.Height(135));
                GUILayout.Label(post.Caption, _bodyStyle);

                if (GUILayout.Button(post.LikedByMe ? $"♥ {post.Likes}" : $"♡ {post.Likes}", _btnStyle, GUILayout.Width(76), GUILayout.Height(24)))
                {
                    post.LikedByMe = !post.LikedByMe;
                    post.Likes += post.LikedByMe ? 1 : -1;
                }

                foreach (string c in post.Comments)
                    GUILayout.Label(c, _subStyle);
                GUILayout.EndVertical();
                GUILayout.Space(8);
            }
            GUILayout.EndScrollView();
        }

        private void PublishSelectedPhoto()
        {
            string[] authors = { "Джебедайя", "Валентина", "Билл", "Боб" };
            string[] replies = { "Невероятный кадр!", "Связь через спутник работает идеально!", "Скорее возвращайтесь на базу!", "Отличный угол обзора!" };
            string reply = $"{authors[UnityEngine.Random.Range(0, authors.Length)]}: {replies[UnityEngine.Random.Range(0, replies.Length)]}";

            _feed.Insert(0, new SocialPost
            {
                Author = "@commander_ksp",
                LocationInfo = _galleryMeta[_selectedPhotoIndex],
                Caption = _draftCaption,
                Photo = _galleryPhotos[_selectedPhotoIndex],
                Likes = UnityEngine.Random.Range(15, 70),
                Comments = { reply }
            });
            _selectedPhotoIndex = -1;
            ShowToast("Пост опубликован!");
        }

        private void DrawNetworkScreen()
        {
            GUILayout.Label("Сеть KerbaLink", _titleStyle);
            GUILayout.Space(8);
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label($"Статус: {(_netStatus.IsConnected ? "Подключено" : "Нет сигнала")}", _cardTitleStyle);
            GUILayout.Label($"Канал: {_netStatus.SignalLabel}\nРетранслятор: {_netStatus.ActiveSatelliteName}\nПинг: {(_netStatus.IsConnected ? _netStatus.PingMs + " мс" : "—")}\nСкорость: {_netStatus.SpeedMbps:F1} Мбит/с\nСпутников в системе: {_netStatus.TotalSatellitesInOrbit}", _bodyStyle);
            GUILayout.EndVertical();
        }

        private void DrawChatScreen()
        {
            GUILayout.Label("K-Chat", _titleStyle);
            GUILayout.Space(12);
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("В разработке", _cardTitleStyle);
            GUILayout.Label("Чат экипажа и голосовые сообщения с ЦУП появятся в следующем обновлении мода.", _bodyStyle);
            GUILayout.EndVertical();
        }

        private void ShowToast(string text)
        {
            _toastText = text;
            _toastTimer = 2.6f;
        }
    }
}
