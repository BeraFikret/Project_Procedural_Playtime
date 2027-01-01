namespace ProjectProceduralPlaytime.Core.Kit
{
    /// <summary>Koridor kitinin parçaları; adlar FBX'teki nesne adlarıyla aynıdır.</summary>
    public enum KitPart
    {
        Kolon_Kaide,
        Kolon_Govde,
        Kolon_Govde_Kirik,
        Kolon_Baslik,
        Kiris_Uc,
        Kiris_Orta,
        Kiris_Orta_Kirik,
        Lamba_Floresan,
        /// <summary>Kırık duvar lambası: tüp duvar boyunca (-Y) sarkar.</summary>
        Lamba_Floresan_Bozuk,
        /// <summary>Kırık tavan lambası: tavana yatırılınca tüp aşağı sarkar.</summary>
        Lamba_Tavan_Bozuk,
        Kablo_Tava,
        Kablo_Tava_Ayak,
        Kablo_Demet,
        Kablo_Sarkan_A,
        Kablo_Sarkan_B,
        Kablo_Sarkan_C,
        Boru_Duz,
        Boru_Dirsek,
        Boru_Kelepce,
        Boru_Vana,
        Izgara,
        Korkuluk_Duz,
        Korkuluk_Dikme,
        Korkuluk_Dikme_Merdiven,
        Korkuluk_Uc,

        // Kit 2 (Koridor_Kiti_2.fbx; DESIGN.md bölüm 22).
        Tutamak_Duz,
        Tutamak_Ayak,
        Tutamak_Uc,
        Kanal_Duz,
        Kanal_Flans,
        Kanal_Agiz,
        Ray_Duz,
        Ray_Tampon,
        Moloz_Yigin,
        Moloz_Serpinti,
        Kablo_Yigin_A,
        Kablo_Yigin_B,
        Beton_Parca,
        Koli,
        Koli_Acik,
        Palet,
        Varil,
        Masa,
        Masa_Yigin,
        Sandalye,
        Yatak,
        Ampul_Ciplak,
        Projektor,
        Fan_Govde,
        Fan_Pervane,

        // Kit 3 (Koridor_Kiti_3.fbx; DESIGN.md bölüm 22-23).
        Alarm_Govde,
        Alarm_Kafa,
    }
}
