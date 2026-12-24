// Zırh giydirilirken örgü ve doku verisine ulaşmanın tek yolu.
//   Tutma: aynı örgünün köşe verisi art arda birkaç kez okunur (yaka kesimi, bölge kesimi, örtü...). Veri ekran kartının
//     belleğindedir; her okuma çizimin bitmesini bekletir. Giydirme boyunca okunan ve üretilen veriler burada tutulur, bitince
//     bırakılır.
//   Ana iş: giydirme ayrı iş parçacığında da yürür (CharacterGear.Hazirla.cs). Ekran kartına dokunan her adım (okuma, yazma,
//     sahne kopyası) o zaman ana iş parçacığında yapılır: birkaç iş parçacığı aynı anda doku ve örgü aktarınca Godot 4.8
//     çizicisi kilitleniyor (bkz. HaritaYukleyici.OnYukle).

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Threading.Tasks;
using Godot;

public static class MeshVeri
{
    [ThreadStatic] static Dictionary<(ulong, int), Godot.Collections.Array> _tutulan;
    [ThreadStatic] static int _derinlik;
    [ThreadStatic] static bool _arkada;
    static Dictionary<(ulong, int), Godot.Collections.Array> Tutulan => _tutulan ??= new();

    /// Giydirme sürüyor mu (veriler tutuluyor mu).
    public static bool Acik => _derinlik > 0;

    /// Giydirme başlar; her Basla için bir Bitir çağrılmalı.
    public static void Basla() => _derinlik++;

    public static void Bitir()
    {
        if (--_derinlik > 0) return;
        _derinlik = 0;
        Tutulan.Clear();
        IncEldiven.DokulariBirak();
    }

    /// Yüzeyin verisi. Dönen dizinin öğeleri değiştirilebilir (kopyadır).
    public static Godot.Collections.Array Al(Mesh mesh, int yuzey)
    {
        if (_derinlik == 0) return mesh.SurfaceGetArrays(yuzey);
        var key = (mesh.GetInstanceId(), yuzey);
        if (!Tutulan.TryGetValue(key, out var arr)) Tutulan[key] = arr = AnaIs(() => mesh.SurfaceGetArrays(yuzey));
        return arr.Duplicate();
    }

    /// Örgüye yüzey ekler; verisi tutulur ki sonraki adım ekran kartından geri okumasın.
    public static void Ekle(ArrayMesh mesh, Mesh.PrimitiveType tur, Godot.Collections.Array arr,
        Godot.Collections.Array<Godot.Collections.Array> sekiller = null, Godot.Collections.Dictionary lod = null, Mesh.ArrayFormat bayrak = 0)
    {
        AnaIs(() => { mesh.AddSurfaceFromArrays(tur, arr, sekiller, lod, bayrak); return 0; });
        if (_derinlik > 0) Tutulan[(mesh.GetInstanceId(), mesh.GetSurfaceCount() - 1)] = arr.Duplicate();
    }

    public static Node3D Kopya(PackedScene sahne) => AnaIs(() => sahne.Instantiate<Node3D>());

    // ------------------------------------------------------------ ayrı iş parçacığı

    static readonly BlockingCollection<Action> Isler = new();

    /// İşi ana iş parçacığında yapar: oradaysak hemen, değilse Pompa yapana dek bekler.
    public static T AnaIs<T>(Func<T> f)
    {
        if (!_arkada) return f();
        var tamam = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        Isler.Add(() =>
        {
            try { tamam.SetResult(f()); }
            catch (Exception e) { tamam.SetException(e); }
        });
        try { return tamam.Task.Result; }
        catch (AggregateException e) { ExceptionDispatchInfo.Capture(e.InnerException).Throw(); throw; }
    }

    /// İşi ayrı iş parçacığında başlatır; bitene dek ana iş parçacığı her karede Pompa çağırmalı.
    public static Task Arkada(Action f) => Task.Run(() =>
    {
        _arkada = true;
        try { f(); }
        finally { _arkada = false; }
    });

    /// Bekleyen ana işleri yapar; en çok ms kadar sürer (o sırada gelen yeni işi de bekler).
    public static void Pompa(double ms)
    {
        var saat = Stopwatch.StartNew();
        while (ms - saat.Elapsed.TotalMilliseconds is > 0 and var kalan && Isler.TryTake(out var f, TimeSpan.FromMilliseconds(kalan))) f();
    }
}
