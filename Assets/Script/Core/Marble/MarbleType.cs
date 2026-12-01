namespace Sentils.Gameplay
{
    // Jenis kelereng tembak. Urutan sama dengan sheet GDD; Default harus tetap 0.
    // Stat ada di MarbleData.cs, perilaku di MarbleAbility.cs. Tombol 1-9 di Editor memilih jenis.
    public enum MarbleType
    {
        Default,     // polos
        GotriBesi,   // berat, +35 Chips tiap kena target
        BolaBekel,   // sangat memantul, +2 Mult tiap pantul dinding
        MataKucing,  // garis bidik 2x, +50 Chips kalau langsung kena
        Karbit,      // meledak di benturan pertama
        Retak,       // membelah jadi 2 di benturan pertama
        Magnet,      // menarik target di dekatnya
        Hantu,       // menembus 2 target, +3 Mult tiap tembus
        Sultan       // +40 Chips dan +$1 tiap target keluar
    }
}
