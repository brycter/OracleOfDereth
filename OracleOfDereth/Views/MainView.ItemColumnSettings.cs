using System;
using VirindiViewService.Controls;

namespace OracleOfDereth
{
    partial class MainView
    {
        private HudCheckBox[] itemColumnChecks;
        private HudButton[] itemColumnFit;
        private static readonly string[] ColumnContexts = { "Inventory", "Trade" };
        private static readonly string[] OptionalColumnNames = { "Cantrips", "Workmanship", "Spells" };
        private static readonly int[] OptionalColumns = { 6, 8, 9 };

        private void InitItemColumnSettings()
        {
            itemColumnChecks = new HudCheckBox[6];
            itemColumnFit = new HudButton[2];
            for (int context = 0; context < 2; context++)
            {
                for (int option = 0; option < 3; option++)
                {
                    int index = context * 3 + option;
                    var checkbox = (HudCheckBox)view[ColumnContexts[context] + "Column" + OptionalColumnNames[option]];
                    itemColumnChecks[index] = checkbox;
                    checkbox.Checked = ItemColumnOptions.Visible(ColumnContexts[context], OptionalColumns[option]);
                    checkbox.Change += ItemColumn_Change;
                }
                itemColumnFit[context] = (HudButton)view[ColumnContexts[context] + "FitColumns"];
                itemColumnFit[context].Hit += FitItemColumns_Hit;
            }
        }

        private void ItemColumn_Change(object sender, EventArgs e)
        {
            int index = Array.IndexOf(itemColumnChecks, sender as HudCheckBox);
            if (index >= 0)
                ItemColumnOptions.SetVisible(ColumnContexts[index / 3], OptionalColumns[index % 3], itemColumnChecks[index].Checked);
        }

        private void FitItemColumns_Hit(object sender, EventArgs e)
        {
            int index = Array.IndexOf(itemColumnFit, sender as HudButton);
            if (index >= 0) ItemColumnOptions.Fit(ColumnContexts[index]);
        }

        private void DisposeItemColumnSettings()
        {
            if (itemColumnChecks != null)
                foreach (var checkbox in itemColumnChecks)
                    if (checkbox != null) checkbox.Change -= ItemColumn_Change;
            if (itemColumnFit != null)
                foreach (var button in itemColumnFit)
                    if (button != null) button.Hit -= FitItemColumns_Hit;
        }
    }
}
