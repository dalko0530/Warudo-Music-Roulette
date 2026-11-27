using System.IO;
using NAudio.Wave;

namespace DonationRoulette;

public static class TestTone
{
    public static string Write(string directory)
    {
        Directory.CreateDirectory(directory);var path=Path.Combine(directory,"output-test.wav");
        using var writer=new WaveFileWriter(path,new WaveFormat(48000,16,1));
        for(var i=0;i<24000;i++){var gain=Math.Min(1,Math.Min(i/2400d,(24000-i)/2400d));writer.WriteSample((float)(.08*gain*Math.Sin(2*Math.PI*440*i/48000)));}
        return path;
    }
}
