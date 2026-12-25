using ProjectProceduralPlaytime.Core.Labs;

namespace ProjectProceduralPlaytime.World
{
    /// <summary>Lab bölüm, iskelet ve oda tiplerinin HUD'daki Türkçe adları.</summary>
    public static class LabNames
    {
        public static string Department(LabDepartment department)
        {
            switch (department)
            {
                case LabDepartment.Dormitory: return "yatakhane";
                case LabDepartment.School: return "okul";
                case LabDepartment.Administration: return "idare";
                case LabDepartment.Observation: return "gözlem";
                case LabDepartment.Records: return "kayıt";
                case LabDepartment.Staff: return "personel";
                case LabDepartment.CellBlock: return "hücre bloğu";
                case LabDepartment.Experiment: return "deney";
                default: return "altyapı";
            }
        }

        public static string Skeleton(LabSkeletonKind skeleton)
        {
            switch (skeleton)
            {
                case LabSkeletonKind.Ring: return "halka";
                case LabSkeletonKind.SpineRibs: return "omurga + kaburga";
                default: return "ızgara";
            }
        }

        public static string Room(LabRoomKind kind)
        {
            switch (kind)
            {
                case LabRoomKind.Dormitory: return "yatakhane";
                case LabRoomKind.Washroom: return "lavabo";
                case LabRoomKind.DiningHall: return "yemekhane";
                case LabRoomKind.Classroom: return "sınıf";
                case LabRoomKind.Playroom: return "oyun odası";
                case LabRoomKind.Reception: return "resepsiyon";
                case LabRoomKind.Office: return "ofis";
                case LabRoomKind.Infirmary: return "revir";
                case LabRoomKind.TestRoom: return "test odası";
                case LabRoomKind.ExamRoom: return "muayene";
                case LabRoomKind.MonitoringRoom: return "izleme odası";
                case LabRoomKind.Archive: return "arşiv";
                case LabRoomKind.RecordsOffice: return "kayıt ofisi";
                case LabRoomKind.StaffQuarters: return "personel odası";
                case LabRoomKind.SecurityPost: return "güvenlik";
                case LabRoomKind.ObservationCell: return "gözlem hücresi";
                case LabRoomKind.ExperimentHall: return "deney salonu";
                case LabRoomKind.OperatingRoom: return "ameliyathane";
                case LabRoomKind.TankHall: return "tank salonu";
                case LabRoomKind.IsolationWard: return "izolasyon";
                case LabRoomKind.PowerRoom: return "güç odası";
                default: return "depo";
            }
        }
    }
}
