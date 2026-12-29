using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using FlotsamMod;

[DataContract]
class Envelope
{
    [DataMember] public byte[] _data = null;
    [DataMember] public Info _info = null;
}
[DataContract]
class Info
{
    [DataMember] public string _name = null;
    [DataMember] public DateTime _timestamp = default;
}
class Program
{
    static Envelope Load(byte[] file)
    {
        using var gzip=new GZipStream(new MemoryStream(file),CompressionMode.Decompress);
        return (Envelope)new DataContractJsonSerializer(typeof(Envelope)).ReadObject(gzip);
    }
    static void Check(bool ok) { if (!ok) throw new Exception("Journal test failed"); }
    static void Main(string[] args)
    {
        Features.Run();
        Plazas.Run();
        LiveTests.Run();
        if(args.Length==2 && args[0]=="--api") { GameApi.Check(args[1]); return; }
        var stamp="639340684122670000";
        Check(JournalSave.SameStamp("639340684122679091",stamp));
        Check(!JournalSave.SameStamp("639340684122680000",stamp));
        Check(!JournalSave.SameStamp("bad",stamp));
        using var sample=new MemoryStream();
        using (var gzip=new GZipStream(sample,CompressionMode.Compress,true))
            gzip.Write(Encoding.UTF8.GetBytes("{\"_data\":[0,255],\"_info\":{\"_name\":\"Sample\"}}"));
        var file=args.Length==0 ? sample.ToArray() : File.ReadAllBytes(args[0]);
        var rows=args.Length==0 ? new[]{stamp,"1,2|3|Q2Fmw6k="} : File.ReadAllLines(args[1]);
        Check(JournalSave.Read(new MemoryStream(file))==null);
        var before=Load(file);
        string time=args.Length==0 ? stamp : before._info._timestamp.Ticks.ToString();
        Check(JournalSave.Decode(rows,time,false)?.Count==rows.Length-1);
        Check(JournalSave.Decode(rows,"1",false)==null);
        Check(JournalSave.Decode(rows,"1",true)?.Count==rows.Length-1);
        foreach (var bad in new[]{"NaN,1|0|WA==","1,2|4|WA==","1,2|1|","3,4|1|WA=="})
        {
            try { JournalSave.Decode(new[]{stamp,"3,4|1|WA==",bad},stamp,false); throw new Exception("bad row"); }
            catch (InvalidDataException) {}
        }
        var saved=JournalSave.Embed(file,rows);
        var after=Load(saved);
        Check(before._data.SequenceEqual(after._data) && before._info._name==after._info._name &&
              before._info._timestamp==after._info._timestamp);
        Check(rows.SequenceEqual(JournalSave.Read(new MemoryStream(saved))));
        try { JournalSave.Embed(saved,rows); throw new Exception("duplicate extension"); }
        catch (InvalidDataException) {}
        if (args.Length==3)
        {
            using var output=File.Open(args[2],FileMode.CreateNew);
            output.Write(saved);
        }
        Console.WriteLine("PASS "+after._info._name+" / "+(rows.Length-1)+" notes, original world intact");
    }
}
