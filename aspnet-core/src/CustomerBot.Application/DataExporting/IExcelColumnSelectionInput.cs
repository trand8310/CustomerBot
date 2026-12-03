using System.Collections.Generic;

namespace CustomerBot.DataExporting;

public interface IExcelColumnSelectionInput
{
    List<string> SelectedColumns { get; set; }
}

