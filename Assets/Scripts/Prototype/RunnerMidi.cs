using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

internal sealed class RunnerMidi
{
    public readonly List<float> Notes = new List<float>();
    public float Duration { get; private set; }

    public static RunnerMidi Read(byte[] data)
    {
        using (var stream = new MemoryStream(data))
        using (var input = new BinaryReader(stream))
        {
            if (input.ReadUInt32() != 0x6468544d || Read32(input) != 6)
                throw new InvalidDataException("Invalid MIDI header.");
            int format = Read16(input);
            int tracks = Read16(input);
            int division = Read16(input);
            if (format > 1 || division == 0 || (division & 0x8000) != 0)
                throw new InvalidDataException("The runner expects MIDI format 0 or 1 with a beat division.");

            var ticks = new SortedSet<int>();
            var tempo = new SortedDictionary<int, int> { { 0, 500000 } };
            int lastTick = 0;
            for (int track = 0; track < tracks; track++)
            {
                if (input.ReadUInt32() != 0x6b72544d)
                    throw new InvalidDataException("Missing MIDI track.");
                int length = Read32(input);
                long end = stream.Position + length;
                if (length < 0 || end > stream.Length) throw new InvalidDataException("Invalid MIDI track length.");
                int tick = 0;
                int runningStatus = 0;
                while (stream.Position < end)
                {
                    tick = checked(tick + Variable(input));
                    int status = input.ReadByte();
                    if (status < 0x80)
                    {
                        stream.Position--;
                        status = runningStatus;
                    }
                    if (status == 0xff)
                    {
                        int type = input.ReadByte();
                        int count = Variable(input);
                        if (stream.Position + count > end) throw new InvalidDataException("Truncated MIDI meta event.");
                        if (type == 0x51 && count == 3)
                            tempo[tick] = (input.ReadByte() << 16) | (input.ReadByte() << 8) | input.ReadByte();
                        else
                            stream.Position += count;
                        if (type == 0x2f) break;
                    }
                    else if (status == 0xf0 || status == 0xf7)
                    {
                        int count = Variable(input);
                        stream.Position += count;
                        runningStatus = 0;
                    }
                    else if (status >= 0x80 && status < 0xf0)
                    {
                        runningStatus = status;
                        int type = status >> 4;
                        input.ReadByte();
                        if (type != 0xc && type != 0xd)
                        {
                            int value = input.ReadByte();
                            if (type == 9 && value != 0) ticks.Add(tick);
                        }
                    }
                    else throw new InvalidDataException("Invalid MIDI status.");
                }
                lastTick = Math.Max(lastTick, tick);
                stream.Position = end;
            }

            var chart = new RunnerMidi();
            foreach (int tick in ticks) chart.Notes.Add(ToSeconds(tick, division, tempo));
            chart.Duration = ToSeconds(lastTick, division, tempo);
            if (chart.Notes.Count == 0 || chart.Duration <= 0)
                throw new InvalidDataException("The runner MIDI has no note cues.");
            return chart;
        }
    }

    private static float ToSeconds(int tick, int division, SortedDictionary<int, int> tempo)
    {
        double seconds = 0;
        int previous = 0;
        int micros = tempo[0];
        foreach (var change in tempo.TakeWhile(change => change.Key <= tick))
        {
            seconds += (change.Key - previous) * (micros / (division * 1000000.0));
            previous = change.Key;
            micros = change.Value;
        }
        return (float)(seconds + (tick - previous) * (micros / (division * 1000000.0)));
    }

    private static int Read16(BinaryReader input) => (input.ReadByte() << 8) | input.ReadByte();
    private static int Read32(BinaryReader input) => (Read16(input) << 16) | Read16(input);

    private static int Variable(BinaryReader input)
    {
        int value = 0;
        for (int i = 0; i < 4; i++)
        {
            int next = input.ReadByte();
            value = (value << 7) | (next & 127);
            if (next < 128) return value;
        }
        throw new InvalidDataException("Invalid MIDI variable length.");
    }
}
