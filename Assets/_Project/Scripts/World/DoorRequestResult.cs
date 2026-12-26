namespace ProjectProceduralPlaytime.World
{
    /// <summary>Kapı isteğinin sonucu (DoorInteractor ipucunu buna göre seçer).</summary>
    public enum DoorRequestResult
    {
        /// <summary>Kapı hareket etmeye başladı.</summary>
        Started,

        /// <summary>İstek sırada ya da arkası kurulmayı bekliyor; kapı sonra açılır.</summary>
        Pending,

        /// <summary>Kapı zaten istenen durumda.</summary>
        AlreadyDone,

        /// <summary>Kilitli (kararı verilmiş, arkası yok).</summary>
        Locked,

        /// <summary>Kanatların arasında bir gövde var; kapanamaz.</summary>
        Blocked,

        /// <summary>Vent ya da kapak: henüz açılmıyor (aşama 2).</summary>
        NotYetOpenable,

        /// <summary>Kapı değil ya da adres geçersiz.</summary>
        Invalid,
    }
}
