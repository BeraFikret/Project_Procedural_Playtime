namespace ProjectProceduralPlaytime.Core.Sites
{
    /// <summary>Katman tabanı: aşamaya göre Plan, Connect ya da Build çağrılır; boş bırakılanlar bir şey yapmaz.</summary>
    public abstract class SiteLayer : ISiteLayer
    {
        public abstract string Id { get; }

        public abstract int Order { get; }

        /// <summary>Varsayılan: Id'den türetilen kanal (LayerChannels.FromId); eski katmanlar eski numarasını verir.</summary>
        public virtual int Channel => LayerChannels.FromId(Id);

        public void Generate(SiteContext context)
        {
            switch (context.Stage)
            {
                case SiteStage.Plan:
                    Plan(context);
                    break;
                case SiteStage.Connect:
                    Connect(context);
                    break;
                default:
                    Build(context);
                    break;
            }
        }

        protected virtual void Plan(SiteContext context)
        {
        }

        protected virtual void Connect(SiteContext context)
        {
        }

        protected virtual void Build(SiteContext context)
        {
        }

        public override string ToString() => $"{Id} ({Order})";
    }
}
