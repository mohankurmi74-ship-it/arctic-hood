using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Sonora
{
    public static class StudioCatalog
    {
        private static readonly string[] Titles = { "Glass Tide", "Night Platform", "Sunday Window" };
        private static readonly string[] Covers = { "glass_harbor", "midnight_telemetry", "koto_tape" };
        private static readonly int[] Tempos = { 94, 112, 82 };
        public static List<TrackItem> Load()
        {
            var tracks = new List<TrackItem>();
            for (int song = 0; song < Titles.Length; song++)
            {
                string path = Path.Combine(Path.GetDirectoryName(typeof(StudioCatalog).Assembly.Location), "Music", Titles[song] + ".wav");
                if (!File.Exists(path)) continue;
                tracks.Add(new TrackItem {
                    Id = "studio-" + song, Title = Titles[song], Artist = "Arctic hood Studio", Album = "After Hours",
                    FilePath = path, ArtKey = Covers[song], Duration = TimeSpan.FromSeconds(64 * 60.0 / Tempos[song]),
                    SourceName = "Arctic hood Studio", Quality = "PCM WAV", ShortRate = "WAV", OutputPath = "Windows audio",
                    AboutArtist = "An original instrumental from the After Hours collection.", Credits = "Arctic hood Studio",
                    LyricsLoaded = true, MetadataEnriched = true, LyricsSource = "Instrumental", LyricsLines = new[] { "Instrumental" }
                });
            }
            return tracks;
        }

        // Build-time synthesis. Playback opens ordinary PCM files.
        public static void BuildMusic(string folder)
        {
            Directory.CreateDirectory(folder);
            const int rate = 22050;
            int[] chords = { 0, -5, -2, -7 };
            int[] melody = { 0, 7, 12, 3, 10, 7, 15, 12 };
            for (int song = 0; song < Titles.Length; song++)
            {
                double beat = 60.0 / Tempos[song];
                int samples = (int)(64 * beat * rate);
                using (var writer = new BinaryWriter(File.Create(Path.Combine(folder, Titles[song] + ".wav"))))
                {
                    writer.Write(Encoding.ASCII.GetBytes("RIFF")); writer.Write(36 + samples * 2);
                    writer.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); writer.Write(16); writer.Write((short)1);
                    writer.Write((short)1); writer.Write(rate); writer.Write(rate * 2); writer.Write((short)2);
                    writer.Write((short)16); writer.Write(Encoding.ASCII.GetBytes("data")); writer.Write(samples * 2);
                    var noise = new Random(47 + song);
                    for (int i = 0; i < samples; i++)
                    {
                        double t = (double)i / rate, b = t / beat;
                        int step = (int)(b * 2), bar = (int)b / 4;
                        double root = 130.81 * Math.Pow(2, (chords[(bar / 2 + song) % 4] + song * 2) / 12.0);
                        double note = root * Math.Pow(2, melody[(step + song + bar / 4) % 8] / 12.0);
                        double age = (b * 2 - step) * beat / 2;
                        double angle = 2 * Math.PI * note * age;
                        double pluck = Math.Min(1, age * 100) * Math.Exp(-age * 10) * (Math.Sin(angle) + .22 * Math.Sin(2 * angle));
                        double hit = (b - (int)b) * beat;
                        double kick = Math.Exp(-hit * 18) * Math.Sin(2 * Math.PI * (46 * hit + 1.5 * (1 - Math.Exp(-hit * 35))));
                        double bass = Math.Sin(Math.PI * root * hit) * Math.Min(1,hit * 80) * Math.Exp(-hit * 5);
                        double hat = Math.Exp(-age * 65) * (noise.NextDouble() - .5);
                        double fade = Math.Min(1, Math.Min(t * 3, (samples-i)/(rate * .8)));
                        writer.Write((short)(fade * (pluck * .31 + bass * .24 + kick * .23 + hat * .12) * 30000));
                    }
                }
            }
        }

        public static List<LibraryEntry> Entries(List<TrackItem> tracks)
        {
            return tracks.ConvertAll(t => new LibraryEntry { Title = t.Title, Subtitle = t.Artist,
                ArtKey = t.ArtKey, Kind = LibraryFilter.Album, TargetTrack = t });
        }
    }
}
