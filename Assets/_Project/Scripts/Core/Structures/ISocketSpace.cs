namespace ProjectProceduralPlaytime.Core.Structures
{
    /// <summary>Çözümün dışındaki dünya: yeni parçanın kutusu boş mu (şaft, kollar, lab bloğu ...)?</summary>
    public interface ISocketSpace
    {
        bool IsFree(in GridBox box);
    }
}
