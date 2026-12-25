using System;
using System.Collections.Generic;
using System.Text;

namespace RDBExplorer.Core.Models;

public class KTGLHeader
{
    public string Magic; // _DRK
    public int Version; // 0000
    public int HeaderSize;
}
