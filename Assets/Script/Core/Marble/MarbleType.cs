namespace Sentils.Gameplay
{
    // =====================================================================================
    //  MarbleType: daftar jenis kelereng TEMBAK (yang ditembak pemain, bukan target).
    //
    //  Urutannya sama dengan sheet GDD Balancing, tab "Daftar Kelereng".
    //  Default HARUS tetap bernilai 0: dipakai sebagai nilai awal dan untuk anak kelereng Retak.
    //
    //  Angka stat tiap jenis ada di MarbleData.cs.
    //  Perilaku khusus tiap jenis ada di MarbleAbility.cs.
    //  Tombol 1-9 di Editor memilih jenis sesuai urutan di bawah (1 = Default, 9 = Sultan).
    // =====================================================================================
    public enum MarbleType
    {
        Default,     // 1. Kelereng Default (Polos)   : tanpa efek
        GotriBesi,   // 2. Gotri Besi                 : berat, +35 Chips tiap kena target
        BolaBekel,   // 3. Bola Bekel                 : sangat memantul, +2 Mult tiap pantul dinding
        MataKucing,  // 4. Mata Kucing (Sniper)       : garis bidik 2x, +50 Chips kalau kena langsung
        Karbit,      // 5. Kelereng Karbit (Petasan)  : meledak di benturan pertama
        Retak,       // 6. Kelereng Retak (Belah)     : membelah jadi 2 di benturan pertama
        Magnet,      // 7. Kelereng Magnet            : menarik target di dekatnya
        Hantu,       // 8. Kelereng Hantu (Bening)    : menembus 2 target pertama, +3 Mult tiap tembus
        Sultan       // 9. Gundu Sultan (Emas)        : +40 Chips dan +$1 tiap target yang keluar
    }
}
