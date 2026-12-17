using System;

namespace Kvartal.World.Light.Tests
{
    public static class ProfileTests
    {
        public static void Run(TestContext t)
        {
            Keyframes(t);
            Lamps(t);
            SkyModel(t);
        }

        static void Keyframes(TestContext t)
        {
            var p = new DayEveningProfile();
            // в самих ключевых кадрах значения таблицы без смешивания
            double[] ks = { 0.0, 0.35, 0.68, 1.0 };
            double[] sunE = { 1.75, 1.48, 1.02, 0.52 };
            double[] expo = { 1.00, 1.04, 1.12, 1.20 };
            for (int i = 0; i < 4; i++)
            {
                var s = p.Sample(ks[i]);
                t.Near(s.SunEnergy, sunE[i], 1e-9, "энергия солнца в кадре k=" + ks[i]);
                t.Near(s.Exposure, expo[i], 1e-9, "экспозиция в кадре k=" + ks[i]);
            }
            var s0 = p.Sample(0.0);
            t.Check(Math.Abs(s0.SunColor.R - 1.0f) < 1e-6 && Math.Abs(s0.SunColor.G - 0xf4 / 255f) < 1e-6, "цвет солнца днём fff4e4");
            t.Near(s0.Evening, 0.0, 1e-12, "вечер = 0 до k = 0,35");
            t.Near(p.Sample(1.0).Evening, 1.0, 1e-12, "вечер = 1 при k = 1");
            t.Near(s0.FloodGain, 0.25, 1e-12, "прожекторы стадиона днём 25 %");
            t.Near(p.Sample(1.0).FloodGain, 1.0, 1e-12, "вечером на полную");
            // k вне диапазона зажимается
            t.Near(p.Sample(-3.0).K, 0.0, 0, "k < 0 -> 0");
            t.Near(p.Sample(9.0).SunEnergy, 0.52, 1e-9, "k > 1 -> 1");
            // солнце: высота днём ~35° (sin 0,62), вечером у горизонта; свет не опускается ниже 0,22 рад
            t.Near(s0.SunDir.Y, Math.Sin(0.62), 1e-5, "солнце днём на высоте 0,62 рад");
            var ev = p.Sample(1.0);
            t.Near(ev.SunDir.Y, Math.Sin(-0.03), 1e-5, "солнце вечером под горизонтом");
            t.Near(ev.LightDir.Y, Math.Sin(0.22), 1e-5, "направленный свет не ниже 0,22 рад (стабильные тени)");
            t.Check(Math.Abs(Math.Sqrt(ev.SunDir.X * ev.SunDir.X + ev.SunDir.Y * ev.SunDir.Y + ev.SunDir.Z * ev.SunDir.Z) - 1.0) < 1e-5, "направление нормировано");
            // плавность: нет скачков на стыках отрезков
            double prev = p.Sample(0.0).SunEnergy;
            double worst = 0;
            for (int i = 1; i <= 1000; i++)
            {
                double cur = p.Sample(i / 1000.0).SunEnergy;
                worst = Math.Max(worst, Math.Abs(cur - prev));
                prev = cur;
            }
            t.Check(worst < 0.02, "энергия солнца меняется плавно (макс. шаг " + worst.ToString("0.0000") + ")");
        }

        static void Lamps(TestContext t)
        {
            var p = new DayEveningProfile();
            t.Near(p.StreetLampGain(0.49, 0.5), 0.0, 0, "до порога фонарь выключен");
            t.Near(p.StreetLampGain(0.5, 0.5), 0.001, 1e-12, "на пороге включается с минимума 0,001");
            t.Near(p.StreetLampGain(0.5 + 0.18, 0.5), 1.0, 1e-12, "через 0,18 цикла полная яркость");
            t.Near(p.StreetLampGain(0.6, 0.5), Mathd.Smooth(0.5, 0.68, 0.6), 1e-12, "разгорается по smoothstep");
            t.Near(p.StreetLampGain(1.0, 0.95), 1.0, 1e-12, "порог у конца цикла: потолок 1,0 в знаменателе");
            // порог у самого конца: диапазон сжимается до min(thr + ramp, 1)
            var m = new SkyCycleModel();
            m.Start();
            var flood = new bool[40];
            flood[39] = true;
            m.RegisterLamps(flood);
            bool inRange = true;
            for (int i = 0; i < 39; i++) if (m.LampThresholds[i] < 0.5 || m.LampThresholds[i] > 0.72) inRange = false;
            t.Check(inRange, "пороги уличных фонарей в 0,50–0,72");
            t.Near(m.LampThresholds[39], -1.0, 0, "прожектор стадиона: порог −1, не гаснет");
            m.SetTime(0.0);
            t.Check(!m.LampPowered[0] && m.LampPowered[39], "днём уличные выключены, прожекторы горят");
            t.Near(m.LampGain[39], 0.25, 1e-9, "прожектор днём на 25 %");
            m.SetTime(1.0);
            bool allOn = true;
            for (int i = 0; i < 40; i++) if (!m.LampPowered[i] || Math.Abs(m.LampGain[i] - 1.0) > 1e-9) allOn = false;
            t.Check(allOn, "вечером все на полную");
            // каскад: фонари включаются не одновременно
            m.SetTime(0.6);
            int on = 0;
            for (int i = 0; i < 39; i++) if (m.LampPowered[i]) on++;
            t.Check(on > 0 && on < 39, "на k = 0,6 включена часть уличных фонарей (" + on + " из 39)");
            // генератор: первые числа с seed 7 повторяемы
            var m2 = new SkyCycleModel();
            m2.Start();
            m2.RegisterLamps(new[] { false, false });
            uint s = 7;
            s = unchecked(s * 1664525u + 1013904223u);
            t.Near(m2.LampThresholds[0], 0.5 + 0.22 * (s / 4294967296.0), 1e-12, "первый порог по ЛКГ seed 7");
        }

        static void SkyModel(TestContext t)
        {
            var m = new SkyCycleModel();
            m.Start();
            t.Near(m.Minutes, 6.0, 0, "по умолчанию переход за 6 минут");
            t.Near(m.K, 0.0, 0, "старт днём");
            m.Tick(180.0);
            t.Near(m.K, 0.5, 1e-12, "через 3 минуты k = 0,5");
            m.Tick(1000.0);
            t.Near(m.K, 1.0, 0, "время не уходит за конец");
            m.Freeze = true;
            m.SetTime(0.3);
            m.Tick(100.0);
            t.Near(m.K, 0.3, 1e-12, "при заморозке время стоит (SetTime работает)");
            // гистерезис направления света: мелкий сдвиг не поворачивает свет, большой поворачивает
            m.SetTime(0.5);
            var d1 = m.Frame.AppliedLightDir;
            m.SetTime(0.5001);
            t.Check(m.Frame.AppliedLightDir.Equals(d1), "сдвиг меньше 0,005 не поворачивает свет");
            m.SetTime(0.9);
            t.Check(!m.Frame.AppliedLightDir.Equals(d1), "большой сдвиг поворачивает свет");
            // HDRI: без текстур смешивание выключено
            m.SetTime(0.0);
            t.Near(m.Frame.HdriMix, 0.0, 0, "без HDRI hdri_mix = 0");
            m.HdriOk = true;
            m.SetTime(0.0);
            t.Near(m.Frame.HdriMix, 0.85, 1e-9, "с HDRI днём hdri_mix = 0,85");
            t.Near(SkyCycleModel.HdriEnergy(1.26), 0.55 / 1.26, 1e-12, "энергия HDRI приводит среднюю яркость к 0,55");
            t.Near(SkyCycleModel.HdriEnergy(0.0), 55.0, 1e-9, "нижний предел средней яркости 0,01");
            // луна поднимается к вечеру: высота от −0,08 до 0,34 рад
            m.SetTime(0.0);
            t.Near(m.Frame.MoonDir.Y, Math.Sin(-0.08), 1e-5, "луна днём под горизонтом");
            m.SetTime(1.0);
            t.Near(m.Frame.MoonDir.Y, Math.Sin(0.34), 1e-5, "луна вечером на 0,34 рад");
            // дождь усиливается к вечеру: 0,35 → 0,75
            m.SetTime(0.0); t.Near(m.Frame.Rain, 0.35, 1e-9, "дождь днём 0,35");
            m.SetTime(1.0); t.Near(m.Frame.Rain, 0.75, 1e-9, "дождь вечером 0,75");
            m.SetTime(0.0); t.Near(m.Frame.Wet, 0.70, 1e-9, "мокрость днём 0,70");
            m.SetTime(1.0); t.Near(m.Frame.Wet, 0.95, 1e-9, "мокрость вечером 0,95");
            t.Near(m.Frame.LitWindows, 0.34, 1e-9, "окна вечером горят на 0,34");
            m.SetTime(0.0); t.Near(m.Frame.LitWindows, 0.0, 1e-9, "днём окна не горят");
        }
    }
}
