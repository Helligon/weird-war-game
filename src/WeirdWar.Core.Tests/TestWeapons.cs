namespace WeirdWar.Core.Tests;

/// <summary>Weapon settings for tests that don't care about firing: every named Section type carries one plain weapon.</summary>
internal static class TestWeapons
{
    public static string Json(params string[] typeIds) =>
        "\"P-HIE-05\":20,\"P-MOR-05\":{\"well-supplied\":10,\"overextended\":-10},\"P-HIE-02\":{\"officer\":6},\"weapons\":{" + string.Join(",", typeIds.Append("officer").Select(t => "\"" + t + "\":\"gun\"")) + "}," +
        "\"P-CMD-05\":{\"gun\":50},\"P-CMD-06\":{\"gun\":60},\"P-CMD-07\":{\"gun\":10},\"P-CMD-08\":10," +
        "\"P-CMD-11\":{\"gun\":1},\"P-CMD-12\":40,\"P-CMD-13\":{\"gun\":1},\"P-CMD-14\":200,\"P-CMD-15\":500,";
}
