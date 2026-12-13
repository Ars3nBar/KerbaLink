using System;
using UnityEngine;

namespace KerbaLink
{
    public struct NetworkStatus
    {
        public bool IsConnected;
        public string SignalLabel;
        public int PingMs;
        public float SpeedMbps;
        public string ActiveSatelliteName;
        public int TotalSatellitesInOrbit;
    }

    public static class KerbaLinkNetwork
    {
        private const string RelayPartName = "kerbaLinkRelayDish";
        private const double SpeedOfLight = 299792458.0;

        public static NetworkStatus EvaluateConnection(Vessel currentVessel)
        {
            NetworkStatus status = new NetworkStatus
            {
                IsConnected = false,
                SignalLabel = "НЕТ СЕТИ",
                PingMs = 9999,
                SpeedMbps = 0f,
                ActiveSatelliteName = "Нет активного шлюза",
                TotalSatellitesInOrbit = 0
            };

            if (currentVessel == null || FlightGlobals.Vessels == null)
                return status;

            // Рядом с ЦУП на Кербине ловит наземный Wi-Fi KSC
            if (currentVessel.mainBody == FlightGlobals.GetHomeBody() && currentVessel.LandedOrSplashed && SpaceCenter.Instance != null)
            {
                double distToKsc = Vector3d.Distance(currentVessel.GetWorldPos3D(), SpaceCenter.Instance.transform.position);
                if (distToKsc < 25000.0)
                {
                    status.IsConnected = true;
                    status.SignalLabel = "KSC Wi-Fi";
                    status.PingMs = Mathf.Max(2, (int)(distToKsc / 1000.0));
                    status.SpeedMbps = 1000f;
                    status.ActiveSatelliteName = "Наземная вышка ЦУП";
                    return status;
                }
            }

            Vessel bestSatellite = null;
            double bestDistance = double.MaxValue;
            int satCount = 0;

            foreach (Vessel v in FlightGlobals.Vessels)
            {
                if (v == null || v == currentVessel) continue;
                if (v.situation != Vessel.Situations.ORBITING && v.situation != Vessel.Situations.SUB_ORBITAL) continue;
                if (!HasKerbaLinkHardware(v)) continue;

                satCount++;

                // У спутника должна быть активная связь до Кербина
                if (v.Connection == null || !v.Connection.IsConnectedHome) continue;

                // Прямая видимость до спутника (планета не перекрывает луч)
                if (!HasLineOfSight(currentVessel.GetWorldPos3D(), v.GetWorldPos3D(), currentVessel.mainBody)) continue;

                double dist = Vector3d.Distance(currentVessel.GetWorldPos3D(), v.GetWorldPos3D());
                if (dist < 15_000_000_000.0 && dist < bestDistance)
                {
                    bestDistance = dist;
                    bestSatellite = v;
                }
            }

            status.TotalSatellitesInOrbit = satCount;

            if (bestSatellite != null)
            {
                status.IsConnected = true;
                status.ActiveSatelliteName = bestSatellite.vesselName;

                double totalPath = bestDistance + Vector3d.Distance(bestSatellite.GetWorldPos3D(), FlightGlobals.GetHomeBody().position);
                int ping = Mathf.Clamp((int)((totalPath * 2.0 / SpeedOfLight) * 1000.0) + 12, 14, 999);
                status.PingMs = ping;

                if (bestDistance < 500_000.0)
                {
                    status.SignalLabel = "5G ORBIT";
                    status.SpeedMbps = 420.5f;
                }
                else if (bestDistance < 5_000_000.0)
                {
                    status.SignalLabel = "4G LTE";
                    status.SpeedMbps = 85.0f;
                }
                else
                {
                    status.SignalLabel = "DEEP-NET";
                    status.SpeedMbps = 12.4f;
                }
            }

            return status;
        }

        private static bool HasKerbaLinkHardware(Vessel v)
        {
            if (v.loaded)
            {
                for (int i = 0; i < v.Parts.Count; i++)
                {
                    if (v.Parts[i] != null && v.Parts[i].partInfo != null && v.Parts[i].partInfo.name == RelayPartName)
                        return true;
                }
            }
            else if (v.protoVessel != null)
            {
                for (int i = 0; i < v.protoVessel.protoPartSnapshots.Count; i++)
                {
                    if (v.protoVessel.protoPartSnapshots[i].partName == RelayPartName)
                        return true;
                }
            }
            return false;
        }

        private static bool HasLineOfSight(Vector3d p1, Vector3d p2, CelestialBody body)
        {
            if (body == null) return true;
            Vector3d center = body.position;
            double radius = body.Radius * 0.98;

            Vector3d d = p2 - p1;
            Vector3d f = p1 - center;

            double a = Vector3d.Dot(d, d);
            double b = 2.0 * Vector3d.Dot(f, d);
            double c = Vector3d.Dot(f, f) - radius * radius;

            double discriminant = b * b - 4.0 * a * c;
            if (discriminant < 0) return true;

            discriminant = Math.Sqrt(discriminant);
            double t1 = (-b - discriminant) / (2.0 * a);
            double t2 = (-b + discriminant) / (2.0 * a);

            return !((t1 >= 0.0 && t1 <= 1.0) || (t2 >= 0.0 && t2 <= 1.0));
        }
    }
}
