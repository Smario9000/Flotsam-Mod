using System;
using System.IO;
using System.Globalization;
using System.Collections.Generic;
using System.IO.Compression;
using System.Text;

namespace FlotsamMod
{
    // Only the outer FlotsamSave object is extended. The original _data and
    // _info JSON are copied verbatim. A plain string needs no mod type at load.
    internal static class JournalSave
    {
        private static readonly byte[] Header=Encoding.ASCII.GetBytes("{\"FlotsamModIslandsV1\":\"");
        private const int Limit=4*1024*1024;
        private static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);

        internal static bool SameStamp(string recorded,string loaded)
        {
            // DataContractJsonSerializer drops sub-millisecond ticks.
            return long.TryParse(recorded,out long a) && long.TryParse(loaded,out long b)
                && a>0 && b>0 && a/TimeSpan.TicksPerMillisecond==b/TimeSpan.TicksPerMillisecond;
        }

        internal sealed class Entry
        {
            internal string Key, Text;
            internal int State;
        }

        // Validate the entire snapshot before allowing any row into the live map.
        internal static List<Entry> Decode(string[] rows,string stamp,bool embedded)
        {
            if (rows==null || rows.Length==0 || !SameStamp(rows[0],embedded ? rows[0] : stamp))
                return null;
            var keys=new HashSet<string>();
            var entries=new List<Entry>();
            for (int i=1;i<rows.Length;i++)
            {
                var fields=rows[i].Split('|');
                var xy=fields[0].Split(',');
                if (fields.Length!=3 || xy.Length!=2 || !Coordinate(xy[0]) || !Coordinate(xy[1]) ||
                    !keys.Add(fields[0]) || !int.TryParse(fields[1],out int state) || state<0 || state>3)
                    throw new InvalidDataException("Invalid island entry");
                string text=Utf8.GetString(Convert.FromBase64String(fields[2]));
                if (string.IsNullOrWhiteSpace(text)) throw new InvalidDataException("Empty island note");
                entries.Add(new Entry{Key=fields[0],State=state,Text=text});
            }
            return entries;
        }

        private static bool Coordinate(string value) =>
            float.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out float n)
                && !float.IsInfinity(n) && !float.IsNaN(n);

        internal static byte[] Embed(byte[] original,string[] rows)
        {
            byte[] payload=Encoding.ASCII.GetBytes(Convert.ToBase64String(Utf8.GetBytes(string.Join("\n",rows))));
            if (payload.Length>Limit) throw new InvalidDataException("Journal too large");
            using (var input=new GZipStream(new MemoryStream(original),CompressionMode.Decompress))
            using (var result=new MemoryStream())
            {
                // Decline unknown formats and previously extended envelopes.
                byte[] start=Encoding.ASCII.GetBytes("{\"_data\":[");
                foreach (byte b in start)
                    if (input.ReadByte()!=b) throw new InvalidDataException("Unexpected save format");
                using (var output=new GZipStream(result,CompressionLevel.Fastest,true))
                {
                    output.Write(Header,0,Header.Length);
                    output.Write(payload,0,payload.Length);
                    output.WriteByte((byte)'"');
                    output.WriteByte((byte)',');
                    output.Write(start,1,start.Length-1);
                    input.CopyTo(output);
                }
                return result.ToArray();
            }
        }

        internal static string[] Read(Stream file)
        {
            using (var input=new BufferedStream(new GZipStream(file,CompressionMode.Decompress,true)))
            {
                foreach (byte b in Header) if (input.ReadByte()!=b) return null;
                var payload=new StringBuilder();
                for (;;)
                {
                    int c=input.ReadByte();
                    if (c=='"') break;
                    if (c<0 || c>127 || payload.Length>=Limit) throw new InvalidDataException("Invalid journal");
                    payload.Append((char)c);
                }
                if (input.ReadByte()!=',') throw new InvalidDataException("Incomplete journal");
                return Utf8.GetString(Convert.FromBase64String(payload.ToString())).Split('\n');
            }
        }
    }
}
