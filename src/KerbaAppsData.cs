using System;
using System.Collections.Generic;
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
        public int TargetLikes;
        public bool LikedByMe;
        public string PendingComment;
        public float CommentDelay;
        public List<string> Comments = new List<string>();
    }

    public class NewsArticle
    {
        public string TimeStr;
        public string Tag;
        public string Headline;
        public string Summary;
    }

    public class KerbaClip
    {
        public string Author;
        public string Title;
        public string Tagline;
        public Color TopColor;
        public Color BottomColor;
        public int Likes;
        public bool Liked;
    }

    public static class KerbaAppsData
    {
        private static readonly string[] NpcAuthors =
        {
            "@jeb_boosters", "@val_orbit", "@bill_wrench",
            "@bob_science", "@werner_vab", "@mortimer_funds"
        };

        private static readonly string[] NpcLocations =
        {
            "Низкая орбита Кербина • 76 км",
            "Цех вертикальной сборки (VAB)",
            "Орбита Муны • 18 км",
            "Станция «Горизонт-1» • 240 км",
            "Взлётная полоса ЦУП",
            "Дальний космос • Траектория Минмуса"
        };

        private static readonly string[] NpcCaptions =
        {
            "Кто-нибудь видел мой гаечный ключ на 14? Кажется, он остался в третьем обтекателе.",
            "Спутник KerbaLink X1 держит сигнал без единого разрыва даже на обратной стороне орбиты!",
            "Вернер сказал, что топлива хватит впритык. Я на всякий случай прикрутил ещё четыре твердотопливных ускорителя.",
            "Закаты с высоты 100 км через новую камеру выглядят просто невероятно.",
            "Бюджет миссии превышен на 40%, зато у нас теперь есть стабильный 5G на орбите!",
            "Проверили телеметрию: пинг до ЦУП всего 18 мс, можно стримить прямо с траектории сближения."
        };

        public static SocialPost CreateRandomNpcPost()
        {
            int a = UnityEngine.Random.Range(0, NpcAuthors.Length);
            int l = UnityEngine.Random.Range(0, NpcLocations.Length);
            int c = UnityEngine.Random.Range(0, NpcCaptions.Length);
            int startLikes = UnityEngine.Random.Range(3, 14);

            return new SocialPost
            {
                Author = NpcAuthors[a],
                LocationInfo = NpcLocations[l],
                Caption = NpcCaptions[c],
                Photo = null,
                Likes = startLikes,
                TargetLikes = startLikes + UnityEngine.Random.Range(15, 65)
            };
        }

        public static List<KerbaClip> GetDefaultClips()
        {
            return new List<KerbaClip>
            {
                new KerbaClip
                {
                    Author = "@jeb_boosters",
                    Title = "Посадка без парашютов на одной тяге 🚀",
                    Tagline = "Спойлер: опоры чуть погнулись, но все живы • #ksp #экстрим",
                    TopColor = new Color(0.85f, 0.25f, 0.18f),
                    BottomColor = new Color(0.18f, 0.08f, 0.28f),
                    Likes = 1420
                },
                new KerbaClip
                {
                    Author = "@val_orbit",
                    Title = "Орбитальный рассвет над Кербином 🌅",
                    Tagline = "Скорость 2295 м/с, высота 85 км • #космос #kerbalink",
                    TopColor = new Color(0.08f, 0.45f, 0.85f),
                    BottomColor = new Color(0.04f, 0.12f, 0.26f),
                    Likes = 3890
                },
                new KerbaClip
                {
                    Author = "@bill_wrench",
                    Title = "Что бывает, если перепутать ступени в VAB 💥",
                    Tagline = "Главное вовремя нажать пробел • #фейл #инженер",
                    TopColor = new Color(0.92f, 0.55f, 0.10f),
                    BottomColor = new Color(0.25f, 0.10f, 0.12f),
                    Likes = 5120
                },
                new KerbaClip
                {
                    Author = "@bob_science",
                    Title = "Тайны загадочных монолитов Муны 🗿",
                    Tagline = "Датчики зашкаливают, передаю данные через 5G • #наука",
                    TopColor = new Color(0.12f, 0.65f, 0.55f),
                    BottomColor = new Color(0.05f, 0.16f, 0.22f),
                    Likes = 2740
                }
            };
        }

        public static string AskKerbaAI(string question, Vessel v, NetworkStatus net)
        {
            string q = (question ?? "").ToLowerInvariant();
            if (v == null)
                return "Нет активного аппарата для анализа телеметрии.";

            double altKm = Math.Round(v.altitude / 1000.0, 1);
            double speed = Math.Round(v.obt_speed, 1);
            double apoKm = v.orbit != null ? Math.Round(v.orbit.ApA / 1000.0, 1) : 0;
            double periKm = v.orbit != null ? Math.Round(v.orbit.PeA / 1000.0, 1) : 0;
            string body = v.mainBody != null ? v.mainBody.displayName.Replace("^N", "") : "Космос";

            if (q.Contains("орбит") || q.Contains("высот") || q.Contains("апоцентр"))
            {
                return $"Телеметрия {v.vesselName}: тело — {body}, текущая высота {altKm} км, апоцентр {apoKm} км, перицентр {periKm} км, орбитальная скорость {speed} м/с.";
            }
            if (q.Contains("сеть") || q.Contains("интернет") || q.Contains("пинг") || q.Contains("связ"))
            {
                return net.IsConnected
                    ? $"Канал {net.SignalLabel} активен через «{net.ActiveSatelliteName}». Текущий пинг: {net.PingMs} мс, скорость: {net.SpeedMbps:F1} Мбит/с."
                    : $"Спутниковая связь отсутствует. На орбите найдено шлюзов KerbaLink: {net.TotalSatellitesInOrbit}. Проверьте прямую видимость.";
            }
            if (q.Contains("топлив") || q.Contains("заряд") || q.Contains("энерг") || q.Contains("совет"))
            {
                return $"Аппарат «{v.vesselName}» (масса {v.GetTotalMass():F2} т) движется со скоростью {speed} м/с. Рекомендую следить за зарядом батарей при передаче данных по KerbaLink.";
            }

            return $"Бортовой ИИ на связи! Аппарат «{v.vesselName}» у тела {body} (высота {altKm} км, скорость {speed} м/с). Спроси про орбиту, связь или топливо.";
        }
    }
}
