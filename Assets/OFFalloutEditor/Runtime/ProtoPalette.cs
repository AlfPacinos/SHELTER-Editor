using System.Collections.Generic;

namespace OFFalloutEditor
{
    /// <summary>Filters the prototypes for the Objects tab. The list is built when the tab is open and kept until the search changes.</summary>
    public sealed class ProtoPalette
    {
        public const int StorageType = -2;

        private ProtoDatabase db;
        private string key = "";
        private readonly List<ProtoInfo> matches = new List<ProtoInfo>();

        public IReadOnlyList<ProtoInfo> Matches(ProtoDatabase protos, string search, int wantedType)
        {
            string query = (search ?? "").Trim().ToLowerInvariant();
            string wanted = wantedType + "/" + query;
            if (!ReferenceEquals(db, protos) || key != wanted)
            {
                db = protos;
                key = wanted;
                matches.Clear();
                if (protos != null) Build(protos, query, wantedType);
            }
            return matches;
        }

        private void Build(ProtoDatabase protos, string query, int wantedType)
        {
            foreach (ProtoInfo info in protos.Catalog)
            {
                if (wantedType == StorageType)
                {
                    if (!(PidUtil.TypeOf(info.Pid) == (int)ObjectType.Item && info.Subtype == 1)) continue;
                }
                else if (wantedType >= 0 && PidUtil.TypeOf(info.Pid) != wantedType) continue;
                if (query.Length > 0)
                {
                    string hay = (info.Name + " " + info.TypeName + " " + info.SubtypeName + " "
                        + ((uint)info.Pid).ToString("X8") + " " + info.Pid).ToLowerInvariant();
                    if (!hay.Contains(query)) continue;
                }
                matches.Add(info);
            }
        }
    }
}
