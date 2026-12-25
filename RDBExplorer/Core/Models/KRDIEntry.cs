using RDBExplorer.Core.Formats.ObjectDatabaseFile;

namespace RDBExplorer.Core.Models
{
    public class KRDIEntry
    {
        public KRDIHeader Header { get; set; }
       /* public List<KRDIParam> KRDIParams { get; set; }
        public byte[] ParamData { get; set; }*/

        public KidsOdbColumn[] Properties { get; set; }
    }
}
