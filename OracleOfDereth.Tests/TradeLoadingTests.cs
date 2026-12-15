using System;
using System.Collections.Generic;
using System.Reflection;
using System.Xml;
using OracleOfDereth;

internal static class TradeLoadingTests
{
    public static void Run()
    {
        const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        var list = new ItemList();
        int refreshed = 0;
        list.OnItemsListChanged = () => refreshed++;
        typeof(ItemList).GetField("refreshPending", hidden).SetValue(list, true);
        typeof(ItemList).GetField("_lastRefresh", hidden).SetValue(list, DateTime.UtcNow.AddSeconds(-1));
        list.FlushRefresh();
        list.FlushRefresh();
        if (refreshed != 1) throw new Exception("Completed appraisals did not flush once or kept repainting an idle list.");

        ItemList.Init();
        var awaiting = (HashSet<int>)typeof(Trade).GetField("awaitingOffers", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
        foreach (Action reset in new Action[] { Trade.Reset, Trade.End, Trade.Init })
        {
            awaiting.Add(123);
            reset();
            if (Trade.PendingOfferCount != 0) throw new Exception("Unresolved offers survived trade reset or shutdown.");
        }

        foreach (string resource in new[] { "mainView", "tradeView" })
        {
            var xml = new XmlDocument();
            using (var stream = typeof(ItemList).Assembly.GetManifestResourceStream("OracleOfDereth." + resource + ".xml"))
                xml.Load(stream);
            foreach (string name in resource == "mainView" ? new[] { "VGInventoryList", "ItemsList" } : new[] { "TradeList" })
            {
                var columns = xml.SelectNodes("//control[@name='" + name + "']/column");
                foreach (XmlNode column in columns)
                    if (column.Attributes["fixedwidth"]?.Value == "0")
                        throw new Exception("VVS treats a zero XML width as a flexible column and can divide by zero.");
                if (columns.Count != 10 || columns[7].Attributes["name"].Value != "Id" ||
                    columns[8].Attributes["name"].Value != "Workmanship" || columns[9].Attributes["name"].Value != "Spells")
                    throw new Exception("Optional item columns changed the stable item ID index.");
            }
        }
    }
}
