using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

// AR 목표 수치 측정 기록 (12/03 결정: 기록 파일 자동 저장).
// 세 손가락 탭으로 측정 표시를 켜면 새 CSV 파일에 기록을 시작하고, 끄면 파일을 닫는다 (시험 하나 = 파일 하나).
// 파일: <persistentDataPath>/measure/hp_<날짜_시각>.csv
//   Android: /sdcard/Android/data/<패키지>/files/measure/ → adb pull로 가져와 pipeline/ar_measure.py로 분석
// 행 종류:
//   F = 프레임마다 인식한 그림 하나: 추적 상태, ARCore 원래 위치, 화면에 보이는 그림 위치, 크기, 상태
//   E = 사건: spawn(등장 시간), vanish(규칙 1·2), reappear, anchor, stabilize, pull, reset, markers
public class MeasureRecorder
{
    public const string Header = "kind,t,dt,image,state,raw_x,raw_y,raw_z,raw_w,world,shown_x,shown_y,shown_z,size_w,vanished,pulled,active,stabilize,anchored,event,value";

    StreamWriter writer;
    float lastFlush;
    readonly StringBuilder sb = new StringBuilder(256);
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public bool Recording => writer != null;
    public string FileName { get; private set; } = "";
    public int Count { get; private set; }      // 이번 실행에서 연 파일 수 (화면 표시용 번호)
    public long Rows { get; private set; }

    public static string Folder => Path.Combine(Application.persistentDataPath, "measure");

    public void Start(string note)
    {
        Stop();
        try
        {
            Directory.CreateDirectory(Folder);
            FileName = "hp_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", Inv) + ".csv";
            writer = new StreamWriter(Path.Combine(Folder, FileName), false, new UTF8Encoding(false), 1 << 16);
            writer.WriteLine("# Hearing Painting AR measure, " + note + ", device " + SystemInfo.deviceModel
                             + ", unity " + Application.unityVersion + ", started " + DateTime.Now.ToString("s", Inv));
            writer.WriteLine(Header);
            Count++;
            Rows = 0;
            lastFlush = Time.unscaledTime;
        }
        catch (Exception e)
        {
            Debug.LogWarning("측정 기록 파일을 열지 못함: " + e.Message);
            writer = null;
        }
    }

    public void Stop()
    {
        if (writer == null)
            return;
        try { writer.Flush(); writer.Dispose(); }
        catch (Exception) { }
        writer = null;
    }

    public void Flush()
    {
        try { writer?.Flush(); }
        catch (Exception) { }
    }

    public void Frame(string image, string state, Vector3 raw, float rawW, PaintingWorld w, bool active, bool stabilize)
    {
        if (writer == null)
            return;
        sb.Clear();
        sb.Append("F,").Append(F(Time.time)).Append(',').Append(F(Time.unscaledDeltaTime)).Append(',')
          .Append(image).Append(',').Append(state).Append(',')
          .Append(F(raw.x)).Append(',').Append(F(raw.y)).Append(',').Append(F(raw.z)).Append(',').Append(F(rawW)).Append(',');
        if (w != null)
        {
            Vector3 p = w.transform.position;
            sb.Append("1,").Append(F(p.x)).Append(',').Append(F(p.y)).Append(',').Append(F(p.z)).Append(',').Append(F(w.Size.x)).Append(',')
              .Append(w.Vanished ? 1 : 0).Append(',').Append(w.PullBusy ? 1 : 0).Append(',').Append(active ? 1 : 0).Append(',')
              .Append(stabilize ? 1 : 0).Append(',').Append(w.Anchor != null ? 1 : 0).Append(",,");
        }
        else
        {
            sb.Append("0,,,,,,,,").Append(stabilize ? 1 : 0).Append(",,,");
        }
        Write();
    }

    public void Event(string name, string image = "", string value = "")
    {
        if (writer == null)
            return;
        sb.Clear();
        sb.Append("E,").Append(F(Time.time)).Append(",,").Append(image).Append(",,,,,,,,,,,,,,,,")
          .Append(name).Append(',').Append(value.Replace(',', ';'));
        Write();
    }

    void Write()
    {
        try
        {
            writer.WriteLine(sb.ToString());
            Rows++;
            if (Time.unscaledTime - lastFlush > 1f)
            {
                writer.Flush();
                lastFlush = Time.unscaledTime;
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("측정 기록 실패: " + e.Message);
            Stop();
        }
    }

    static string F(float v) => v.ToString("0.#####", Inv);
}
