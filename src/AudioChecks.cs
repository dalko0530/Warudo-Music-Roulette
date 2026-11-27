using System.IO;
using NAudio.Wave;

namespace DonationRoulette;

public static class AudioChecks
{
    private sealed class Ones(int channels=1):ISampleProvider
    {
        public WaveFormat WaveFormat=>WaveFormat.CreateIeeeFloatWaveFormat(1000,channels);
        public int Read(float[] buffer,int offset,int count){Array.Fill(buffer,1f,offset,count);return count;}
    }
    public static void Run(string[] files,bool generatedTone=true)
    {
        if(files.Length==0)throw new ArgumentException("Supply generated WAV and MP3 file paths");
        var count=0;void Check(bool ok,string name){if(!ok)throw new Exception(name);count++;}
        var provider=AudioEngine.TestSegment(new Ones(),1,.2,.2,.5f,.25f);var samples=new float[1000];
        Check(provider.Read(samples,0,samples.Length)==1000,"configured segment sample length");
        Check(samples[0]==0&&Math.Abs(samples[100]-.0625)<.0001,"fade in combines per-track and master gain");
        Check(Math.Abs(samples[500]-.125)<.0001&&samples[^1]<.001,"steady gain and fade out");
        Check(provider.Read(samples,0,samples.Length)==0,"segment completes exactly once");
        var stereo=AudioEngine.TestSegment(new Ones(2),.1,.02,.02,1,1);var pair=new float[200];stereo.Read(pair,0,pair.Length);
        Check(Enumerable.Range(0,100).All(i=>pair[i*2]==pair[i*2+1]),"stereo channels share the same fade envelope per frame");
        var descriptions=new List<string>();
        foreach(var file in files)
        {
            using var reader=new AudioFileReader(file);var candidate=new Candidate("decode","decode",1,file,End:Math.Min(.4,reader.TotalTime.TotalSeconds),FadeIn:.05,FadeOut:.05);
            AudioEngine.ValidateSegment(candidate,reader.TotalTime.TotalSeconds);count++;
            var buffer=new float[4096];long read=0;float peak=0;int n;
            while((n=reader.Read(buffer,0,buffer.Length))>0){read+=n;for(var i=0;i<n;i++){if(!float.IsFinite(buffer[i]))throw new Exception("Non-finite decoded sample");peak=Math.Max(peak,Math.Abs(buffer[i]));}}
            Check(read>0&&peak>0,"decoded audible samples from "+Path.GetExtension(file));
            reader.Position=0;
            var full=AudioEngine.TestSegment(reader,null,0,0,1,1);long fullRead=0;
            while((n=full.Read(buffer,0,buffer.Length))>0)fullRead+=n;
            Check(fullRead==read,"full song output includes every decoded sample");
            Check(reader.TotalTime.TotalSeconds>=.4&&(!generatedTone||reader.TotalTime.TotalSeconds<1),generatedTone?"generated tone duration":"music duration");
            descriptions.Add(Path.GetExtension(file)+": "+read+" samples decoded");
        }
        File.WriteAllText(Path.Combine(AppContext.BaseDirectory,generatedTone?"audio-file-test-result.txt":"library-audio-test-result.txt"),$"PASS {count} checks; "+string.Join("; ",descriptions)+"; no output device opened; "+DateTimeOffset.UtcNow.ToString("O"));
    }
}
