// Zırh giydirilirken aynı örgünün köşe verisi art arda birkaç kez okunur (yaka kesimi, bölge kesimi, örtü...). Bu veri
// ekran kartının belleğinde durur; her okuma çizimin bitmesini bekletir ve görünür bir takılma yapar. Giydirme boyunca okunan ve
// üretilen veriler burada tutulur, giydirme bitince bırakılır. Her iş parçacığının kendi tuttuğu vardır (GiyimHazirla.cs).

using System.Collections.Generic;
using Godot;

public static class MeshVeri
{
    [System.ThreadStatic] static Dictionary<(ulong, int), Godot.Collections.Array> _tutulan;
    [System.ThreadStatic] static int _derinlik;
    static Dictionary<(ulong, int), Godot.Collections.Array> Tutulan => _tutulan ??= new();

    /// Giydirme sürüyor mu (veriler tutuluyor mu).
    public static bool Acik => _derinlik > 0;

    /// Giydirme başlar; her Basla için bir Bitir çağrılmalı.
    public static void Basla() => _derinlik++;

    public static void Bitir()
    {
        if (--_derinlik <= 0) { _derinlik = 0; Tutulan.Clear(); IncEldiven.DokulariBirak(); }
    }

    /// Yüzeyin verisi. Dönen dizinin öğeleri değiştirilebilir (kopyadır).
    public static Godot.Collections.Array Al(Mesh mesh, int yuzey)
    {
        if (_derinlik == 0) return mesh.SurfaceGetArrays(yuzey);
        var key = (mesh.GetInstanceId(), yuzey);
        if (!Tutulan.TryGetValue(key, out var arr)) Tutulan[key] = arr = mesh.SurfaceGetArrays(yuzey);
        return arr.Duplicate();
    }

    /// Yeni kurulan yüzeyin verisi: sonraki adım ekran kartından geri okumasın.
    public static void Koy(Mesh mesh, int yuzey, Godot.Collections.Array arr)
    {
        if (_derinlik > 0) Tutulan[(mesh.GetInstanceId(), yuzey)] = arr.Duplicate();
    }
}
