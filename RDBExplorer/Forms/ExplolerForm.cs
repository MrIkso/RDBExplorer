using CsvHelper;
using CsvHelper.Configuration;
using RDBExplorer.Core;
using RDBExplorer.Core.Formats.LangFile;
using RDBExplorer.Core.Formats.LayeredFile;
using RDBExplorer.Core.Formats.ObjectDatabaseFile;
using RDBExplorer.Core.Formats.TexInfo;
using RDBExplorer.Core.Models;
using RDBExplorer.Models;
using RDBExplorer.Services;
using RDBExplorer.Utils;
using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using static RDBExplorer.Utils.ListViewExtentions;

namespace RDBExplorer.Forms
{
    public partial class ExplolerForm : Form
    {
        private ArchiveExploler _archiveExploler;
        private ContextMenuStrip _contextMenu;
        private int _sortColumn = -1;
        private SortOrder _sortOrder = SortOrder.Ascending;
        private string _currentlyOpenedFile = string.Empty;
        private List<RDBEntry> _filteredDisplayList = new();
        private CancellationTokenSource _filterCts;
        private HashSet<long> _modifiedKtids = new();
        private string _version = "1.0.4";

        public ExplolerForm()
        {
            InitializeComponent();
            SetupListView();
            SetupContextMenu();
            SetupInlinePreview();
            SetupContainerBrowser();
            SetupDarkMode();
            archiveList.ColumnClick += ArchiveList_ColumnClick;
        }

        private void SetupListView()
        {
            archiveList.View = View.Details;
            archiveList.FullRowSelect = true;
            archiveList.GridLines = true;
            archiveList.Columns.Clear();
            archiveList.Columns.Add("Name", 250);
            archiveList.Columns.Add("Type", 200);
            archiveList.Columns.Add("Size", 100);
            archiveList.Columns.Add("Container", 200);
            archiveList.Columns.Add("Hash", 200);
            archiveList.VirtualMode = true;
            archiveList.VirtualListSize = 0;
            archiveList.RetrieveVirtualItem += ArchiveList_RetrieveVirtualItem;
            archiveList.SelectedIndexChanged += ArchiveList_SelectedIndexChanged;
            archiveList.VirtualItemsSelectionRangeChanged += ArchiveList_VirtualItemsSelectionRangeChanged;
            // The Hash column is the last column; use all remaining list width so
            // the header/body never expose an unthemed strip to its right.
            archiveList.Resize += (_, _) => FillHashColumn();
            archiveList.ColumnWidthChanged += (_, _) => FillHashColumn();
            archiveList.HandleCreated += (_, _) =>
            {
                if (!IsDisposed && IsHandleCreated)
                    BeginInvoke(new Action(FillHashColumn));
            };
            Shown += (_, _) => FillHashColumn();
        }

        private bool _fillingHashColumn;

        private void FillHashColumn()
        {
            if (_fillingHashColumn || !archiveList.IsHandleCreated ||
                archiveList.Columns.Count < 5 || archiveList.ClientSize.Width <= 0)
                return;

            // ClientSize excludes the native vertical scrollbar when visible.
            // When the other columns cannot fit, retain a readable minimum Hash
            // width and allow normal horizontal scrolling instead of clipping.
            int fixedWidth = 0;
            for (int i = 0; i < archiveList.Columns.Count - 1; i++)
                fixedWidth += archiveList.Columns[i].Width;

            int target = Math.Max(100, archiveList.ClientSize.Width - fixedWidth);
            ColumnHeader hash = archiveList.Columns[archiveList.Columns.Count - 1];
            if (hash.Width == target) return;
            try
            {
                _fillingHashColumn = true;
                hash.Width = target;
            }
            finally { _fillingHashColumn = false; }
        }

        private void SetupContextMenu()
        {
            _contextMenu = new ContextMenuStrip();

            var extractItem = new ToolStripMenuItem("Extract Selected");
            extractItem.Click += async (s, e) => await ExtractSelectedFiles();

            var exportWithTexturesItem = new ToolStripMenuItem("Export with Textures");
            exportWithTexturesItem.Click += async (s, e) => await ExportModelWithTextures();

            _contextMenu.Opening += (s, e) =>
            {
                if (archiveList.SelectedIndices.Count > 0)
                {
                    var entry = _filteredDisplayList[archiveList.SelectedIndices[0]];
                    KTFileType tFileType = (KTFileType)entry.TypeInfoKtid;
                    bool show = tFileType == KTFileType.ModelData || tFileType == KTFileType.StreamingMeshletModelData;
                    exportWithTexturesItem.Visible = show;
                }
            };


            var renameItem = new ToolStripMenuItem("Rename File");
            renameItem.Click += (s, e) => RenameSelectedFile();

            var copyNameItem = new ToolStripMenuItem("Copy Name");
            copyNameItem.Click += (s, e) => CopySelectedSubItemsToClipboard(0);

            var copyTypeItem = new ToolStripMenuItem("Copy Type");
            copyTypeItem.Click += (s, e) => CopySelectedSubItemsToClipboard(1);

            var copyHashItem = new ToolStripMenuItem("Copy Hash");
            copyHashItem.Click += (s, e) => CopySelectedSubItemsToClipboard(2);

            var copyContainerPathItem = new ToolStripMenuItem("Copy Container Name");
            copyContainerPathItem.Click += (s, e) => CopySelectedSubItemsToClipboard(3);
            var injectData = new ToolStripMenuItem("Inject New Data");
            injectData.Click += async (s, e) => await UpdateEntryData();

            _contextMenu.Items.Add(extractItem);
            _contextMenu.Items.Add(exportWithTexturesItem);
            _contextMenu.Items.Add(new ToolStripSeparator());
            _contextMenu.Items.Add(renameItem);
            _contextMenu.Items.Add(new ToolStripSeparator());
            _contextMenu.Items.Add(copyNameItem);
            _contextMenu.Items.Add(copyTypeItem);
            _contextMenu.Items.Add(copyHashItem);
            _contextMenu.Items.Add(copyContainerPathItem);
            _contextMenu.Items.Add(new ToolStripSeparator());
            _contextMenu.Items.Add(injectData);

            archiveList.ContextMenuStrip = _contextMenu;
        }

        private void CopySelectedSubItemsToClipboard(int mode)
        {
            if (archiveList.SelectedIndices.Count == 0)
                return;

            var item = _filteredDisplayList[archiveList.SelectedIndices[0]];

            string textToCopy = string.Empty;
            if (mode == 0)
            {
                textToCopy = item.Name;
            }
            else if (mode == 1)
            {
                textToCopy = $"0x{item.TypeInfoKtid:X8}";
            }
            else if (mode == 2)
            {
                textToCopy = $"0x{item.FileKtid:X8}";
            }
            else if (mode == 3)
            {
                textToCopy = item.Location.ContainerPath;
            }
            if (!string.IsNullOrEmpty(textToCopy))
            {
                Clipboard.SetText(textToCopy);
            }
        }

        private void ArchiveList_ColumnClick(object sender, ColumnClickEventArgs e)
        {
            _sortOrder = (e.Column == _sortColumn && _sortOrder == SortOrder.Ascending)
                         ? SortOrder.Descending
                         : SortOrder.Ascending;
            _sortColumn = e.Column;

            _filteredDisplayList.Sort((x, y) =>
            {
                int result = e.Column switch
                {
                    0 => string.Compare(x.Name, y.Name),
                    1 => string.Compare(x.TypeName, y.TypeName),
                    2 => x.FileSize.CompareTo(y.FileSize),
                    3 => string.Compare(x.Location.ContainerPath, y.Location.ContainerPath),
                    4 => x.FileKtid.CompareTo(y.FileKtid),
                    _ => 0
                };
                return (_sortOrder == SortOrder.Ascending) ? result : -result;
            });

            archiveList.Invalidate();
            QueueSelectedResourcePreview();
        }

        private void ArchiveList_RetrieveVirtualItem(object sender, RetrieveVirtualItemEventArgs e)
        {
            if (e.ItemIndex >= 0 && e.ItemIndex < _filteredDisplayList.Count)
            {
                var entry = _filteredDisplayList[e.ItemIndex];
                string displayName = !string.IsNullOrEmpty(entry.Name) ? entry.Name : $"0x{entry.FileKtid:X8}";

                ListViewItem lvi = new ListViewItem(displayName);
                lvi.SubItems.Add(entry.TypeName ?? "");
                lvi.SubItems.Add(Sizer.Suffix(entry.FileSize, 2));
                lvi.SubItems.Add(entry.Location.ContainerPath ?? "");
                lvi.SubItems.Add($"0x{entry.FileKtid:X8}");
                lvi.Tag = entry;
                if (_modifiedKtids.Contains(entry.FileKtid))
                {
                    lvi.BackColor = Color.LightGreen;
                }
                e.Item = lvi;
            }
        }

        private async void openToolStripMenuItem_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "Select RDB Database File";
                ofd.Filter = "RDB Files|*.rdb";
                if (ofd.ShowDialog() == DialogResult.OK)
                {
                    ResetInlinePreview();
                    toolStripStatusLabel.Text = "Loading RDB and RDX index...";

                    await Task.Run(() =>
                    {
                        _currentlyOpenedFile = ofd.FileName;
                        SetTitle();
                        _archiveExploler = null;
                        _archiveExploler = new ArchiveExploler();
                        _archiveExploler.Browse(_currentlyOpenedFile);
                    });

                    _modifiedKtids.Clear();
                    _filteredDisplayList.Clear();
                    extractAllToolStripMenuItem.Enabled = true;
                    grabNamesToolStripMenuItem.Enabled = true;
                    grabAllMagicHeadersToolStripMenuItem.Enabled = true;
                    generateModelDatabaseToolStripMenuItem.Enabled = true;

                    PopulateTypeFilter();
                    PopulateContainerBrowser();
                    ShowFiles(filterBox.Text);
                }
            }
        }

        private async void ShowFiles(string filter = "")
        {
            if (_archiveExploler?.RDBEntries == null)
                return;

            _filterCts?.Cancel();
            _filterCts = new CancellationTokenSource();
            var token = _filterCts.Token;

            toolStripStatusLabel.Text = "Filtering...";

            var search = filter.Trim();
            var selectedContainer = _selectedContainerPath;
            var archive = _archiveExploler;
            var checkedTypes = new HashSet<string>(typeFilterComboBox.CheckedItems.Cast<string>());
            bool hasTypeFilter = checkedTypes.Count > 0;
            bool hasTextFilter = !string.IsNullOrEmpty(search);

            try
            {
                var results = await Task.Run(() =>
                {
                    IEnumerable<RDBEntry> query = archive.RDBEntries;
                    if (selectedContainer != null)
                        query = query.Where(e => string.Equals(e.Location?.ContainerPath, selectedContainer, StringComparison.OrdinalIgnoreCase));
                    if (hasTypeFilter)
                    {
                        query = query.Where(e => checkedTypes.Contains(e.TypeName ?? "Unknown"));
                    }
                    if (hasTextFilter)
                    {
                        query = query.Where(entry =>
                            (entry.Name != null && entry.Name.Contains(search, StringComparison.OrdinalIgnoreCase)) ||
                            (entry.TypeName != null && entry.TypeName.Contains(search, StringComparison.OrdinalIgnoreCase)) ||
                            (entry.Location?.ContainerPath?.Contains(search, StringComparison.OrdinalIgnoreCase) == true) ||
                            $"0x{entry.FileKtid:X8}".Contains(search, StringComparison.OrdinalIgnoreCase)
                        );
                    }

                    return query.ToList();
                }, token);

                token.ThrowIfCancellationRequested();
                ResetInlinePreview();
                _filteredDisplayList = results;
                archiveList.VirtualListSize = _filteredDisplayList.Count;
                // Changing the row count can show/hide the vertical scrollbar,
                // which changes the horizontal space available for Hash.
                if (archiveList.IsHandleCreated)
                    BeginInvoke(new Action(FillHashColumn));
                archiveList.Invalidate();
                QueueSelectedResourcePreview();

                toolStripStatusLabel.Text = $"Files shown: {_filteredDisplayList.Count} / Total: {_archiveExploler.RDBEntries.Count}";
            }
            catch (OperationCanceledException) { }
        }

        private async Task UpdateEntryData()
        {
            if (archiveList.SelectedIndices.Count == 0)
            {
                MessageBox.Show("Select an entry to update", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            int selectedIndex = archiveList.SelectedIndices[0];
            var entry = _filteredDisplayList[selectedIndex];

            using var ofd = new OpenFileDialog();
            ofd.Title = "Select file to update entry data";
            ofd.Filter = "All files|*.*";
            ofd.Multiselect = false;

            if (ofd.ShowDialog() != DialogResult.OK) return;

            string sourceFilePath = ofd.FileName;
            string errorMessage = null;

            toolStripStatusLabel.Text = "Injecting data...";

            await Task.Run(() =>
            {
                try
                {
                    byte[] data = File.ReadAllBytes(sourceFilePath);
                    var result = _archiveExploler.InjectData(entry, data, _currentlyOpenedFile);
                    if (!result.IsSuccessed)
                    {
                        errorMessage = result.ErrorMessage;
                    }
                }
                catch (Exception ex)
                {
                    errorMessage = ex.Message;
                }
            });

            if (errorMessage != null)
            {
                MessageBox.Show($"Inject failed: {errorMessage}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            else
            {
                _modifiedKtids.Add(entry.FileKtid);
                archiveList.RedrawItems(selectedIndex, selectedIndex, false);

                toolStripStatusLabel.Text = "Inject successful.";
                MessageBox.Show($"Successfully injected! Updated: {Path.GetFileName(_currentlyOpenedFile)}\nContainer: {entry.Location.ContainerPath}",
                                "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private async Task ExtractFiles(bool extractAll)
        {
            List<RDBEntry> entriesToProcess;

            if (extractAll)
            {
                entriesToProcess = _archiveExploler.RDBEntries;
            }
            else
            {
                entriesToProcess = archiveList.SelectedIndices.Cast<int>().Select(idx => _filteredDisplayList[idx]).ToList();
            }

            if (entriesToProcess.Count == 0) return;

            using var fbd = new FolderBrowserDialog();
            if (fbd.ShowDialog() != DialogResult.OK)
            {
                return;
            }

            string outputDir = fbd.SelectedPath;
            int total = entriesToProcess.Count;

            _contextMenu.Enabled = false;
            archiveList.Enabled = false;
            filterBox.Enabled = false;
            typeFilterComboBox.Enabled = false;
            progressBarOperation.Value = 0;
            progressBarOperation.Maximum = total;

            var progress = new Progress<int>(count =>
            {
                progressBarOperation.Value = count;
                int percent = (int)((double)count / total * 100);
                toolStripStatusLabel.Text = $"Extracting: {count} / {total} ({percent}%)";
            });

            var errors = new ConcurrentBag<string>();

            await Task.Run(() =>
            {
                int processedCount = 0;
                foreach (var entry in entriesToProcess)
                {
                    try
                    {
                        var result = _archiveExploler.Extract(entry, outputDir, exportWitchNameToolStripMenuItem.Checked);
                        if (!result.IsSuccessed)
                        {
                            errors.Add($"[{entry.FileKtid:X8}] {result.ErrorMessage}");
                        }
                    }
                    catch (Exception ex)
                    {
                        errors.Add($"[{entry.FileKtid:X8}] Critical error: {ex.Message}");
                    }

                    processedCount++;
                    ((IProgress<int>)progress).Report(processedCount);
                }
            });

            _contextMenu.Enabled = true;
            archiveList.Enabled = true;
            filterBox.Enabled = true;
            typeFilterComboBox.Enabled = true;
            toolStripStatusLabel.Text = $"Finished. Errors: {errors.Count}";

            if (errors.Count > 0)
            {
                string errorLog = string.Join(Environment.NewLine, errors.Take(10));
                if (errors.Count > 10) errorLog += Environment.NewLine + "...and more.";

                MessageBox.Show($"Completed with {errors.Count} errors.{Environment.NewLine}{Environment.NewLine}Log:{Environment.NewLine}{errorLog}",
                    "Finished", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            else
            {
                MessageBox.Show($"Successfully extracted {total} files!", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private async Task ExtractSelectedFiles()
        {
            await ExtractFiles(false);
        }

        private async Task ExportModelWithTextures()
        {
            if (archiveList.SelectedIndices.Count == 0)
                return;

            var entry = _filteredDisplayList[archiveList.SelectedIndices[0]];

            using var fbd = new FolderBrowserDialog();
            if (fbd.ShowDialog() != DialogResult.OK)
                return;
            try
            {
                string folderName = !string.IsNullOrEmpty(entry.Name) ? entry.Name : entry.FileKtid.ToString("X8");
                string targetDir = Path.Combine(fbd.SelectedPath, Path.GetFileNameWithoutExtension(folderName));
                if (!Directory.Exists(targetDir))
                {
                    Directory.CreateDirectory(targetDir);
                }

                uint[] textureHashes = Array.Empty<uint>();
                TextureMapService.Instance.ModelToTextures.TryGetValue(entry.FileKtid, out textureHashes);

                int totalSteps = 1 + (textureHashes?.Length ?? 0);
                progressBarOperation.Value = 0;
                progressBarOperation.Maximum = totalSteps;
                archiveList.Enabled = false;
                _contextMenu.Enabled = false;

                await Task.Run(() =>
                {
                    this.Invoke(new Action(() => toolStripStatusLabel.Text = $"Exporting model: {entry.Name}..."));
                    _archiveExploler.Extract(entry, targetDir, true);

                    this.Invoke(new Action(() => progressBarOperation.Value = 1));

                    if (textureHashes != null)
                    {
                        for (int i = 0; i < textureHashes.Length; i++)
                        {
                            uint texHash = textureHashes[i];
                            var texEntry = _archiveExploler.FindEntryByKtId(texHash);

                            if (texEntry != null)
                            {
                                this.Invoke(new Action(() => toolStripStatusLabel.Text = $"Exporting texture {i + 1}/{textureHashes.Length}: 0x{texHash:X8}"));
                                _archiveExploler.Extract(texEntry, targetDir, true);
                            }
                            this.Invoke(new Action(() => progressBarOperation.Value = Math.Min(i + 2, totalSteps)));
                        }
                    }
                });

                // toolStripStatusLabel.Text = $"Successfully exported to: {targetDir}";
                MessageBox.Show($"Export finished!\nModel and {textureHashes?.Length ?? 0} textures saved to folder.",
                                "Export Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Export failed: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                archiveList.Enabled = true;
                _contextMenu.Enabled = true;
                progressBarOperation.Value = 0;
            }
        }


        Dictionary<uint, string> names = new Dictionary<uint, string>();
        private HashSet<string> usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private async Task GrabNames(bool isGrabMagic)
        {
            if (_archiveExploler?.RDBEntries == null)
                return;

            NameGrabber nameGrabber = new NameGrabber(_archiveExploler.RDBEntries.Select(entry => entry.FileKtid));
            int total = _archiveExploler.RDBEntries.Count;
            int current = 0;
            int grabbedCount = 0;

            toolStripStatusLabel.Text = "Grabbing internal names...";

            await Task.Run(() =>
            {
                foreach (var entry in _archiveExploler.RDBEntries)
                {
                    current++;
                    KTFileType fileType = (KTFileType)entry.TypeInfoKtid;
                    if (isGrabMagic)
                    {
                        byte[]? data = _archiveExploler.GetEntryData(entry);

                        if (data != null)
                        {
                            nameGrabber.Load(data, entry.FileKtid, fileType, true);
                            grabbedCount++;
                        }
                    }
                    else
                    {

                        bool isRelevant = fileType is KTFileType.G1COXFile
                                                  or KTFileType.G1MXFile
                                                  or KTFileType.G1PFile 
                                                  or KTFileType.ObjectDatabaseFile;
                        if (isRelevant)
                        {
                            byte[]? data = _archiveExploler.GetEntryData(entry);

                            if (data != null)
                            {
                                nameGrabber.Load(data, entry.FileKtid, fileType, false);
                                grabbedCount++;
                            }
                        }
                    }

                    if (current % 50 == 0)
                    {
                        this.Invoke(new Action(() =>
                        {
                            toolStripStatusLabel.Text = $"Scanning: {current}/{total} | Found: {nameGrabber.GrabbedNames.Count}";
                        }));
                    }
                }

                string savePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "grabbed_names.csv");
                nameGrabber.SaveToFile(savePath);
            });

            MessageBox.Show($"Done! Grabbed {nameGrabber.GrabbedNames.Count} names.\nSaved to: grabbed_names.csv",
                            "Name Grabber", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void RenameByScreenLayout(RDBEntry dbEntry, byte[] objectDb)
        {
            List<RDBEntry> rDBEntries = new List<RDBEntry>();
            rDBEntries.Add(dbEntry);
            KidsObjDbParser objDbParser = new KidsObjDbParser();
            objDbParser.Load(objectDb);

            var kidsOdbObjectFile = objDbParser.KidsOdbObjectFile;
            // load all deperencies 
            var uniqueKtids = new HashSet<uint>();
            foreach (var obj in kidsOdbObjectFile.Objects)
            {
                if (!string.IsNullOrEmpty(obj.TypeName) && obj.TypeName.Contains("StaticScreenLayoutTextures"))
                {
                    foreach (var col in obj.Columns)
                    {
                        OBJDBPropertyType propertyType = col.Type;
                        bool hasName = !string.IsNullOrEmpty(col.PropertyName);
                        bool shouldCheck = (hasName && col.PropertyName.Contains("Hash", StringComparison.OrdinalIgnoreCase))
                        || (!hasName && propertyType == OBJDBPropertyType.UInt32);

                        if (shouldCheck)
                        {
                            foreach (var val in col.Values)
                            {
                                if (val is uint ktid && ktid > 1000)
                                {
                                    uniqueKtids.Add(ktid);
                                }
                            }
                        }
                    }
                }
            }

            // read reference and read textinfo

            string baseName = string.Empty;
            foreach (uint id in uniqueKtids)
            {
                RDBEntry? entry = _archiveExploler.FindEntryByKtId(id);
                if (entry != null)
                {
                    rDBEntries.Add(entry);
                    KTFileType fileType = (KTFileType)entry.TypeInfoKtid;
                    if (fileType == KTFileType.StaticScreenLayoutTexInfoFile)
                    {
                        byte[]? data = _archiveExploler.GetEntryData(entry);
                        if (data != null)
                        {
                            TextInfoParser textInfoParser = new TextInfoParser();
                            textInfoParser.Load(data);
                            var texInfoFile = textInfoParser.TexInfoFile;
                            var textInfo = texInfoFile.Entries.First<TextInfoEntry>();
                            string name = textInfo.TextureName;
                            baseName = name;
                            /* string[] parts = name.Split('_');
                             if (parts.Length > 1)
                             {
                                  baseName = string.Join("_", parts.Take(parts.Length - 1));

                             }*/
                        }
                    }
                }
            }

            if (string.IsNullOrEmpty(baseName))
            {
                return;
            }
            foreach (RDBEntry rdb in rDBEntries)
            {
                string extension = TypeIDHelper.GetExtension(rdb.TypeInfoKtid);
                string candidateName = $"{baseName}{extension}";

                if (names.ContainsKey(rdb.FileKtid))
                    continue;
                if (usedNames.Contains(candidateName))
                {
                    int index = 1;
                    string newName;
                    do
                    {
                        newName = $"{baseName}_{index}{extension}";
                        index++;
                    }
                    while (usedNames.Contains(newName));

                    candidateName = newName;
                }

                if (names.TryAdd(rdb.FileKtid, candidateName))
                {
                    usedNames.Add(candidateName);
                }
            }
        }

        private void SaveDictionary(Dictionary<uint, string> dictionary, string path)
        {
            var config = new CsvConfiguration(CultureInfo.InvariantCulture)
            {
                HasHeaderRecord = false
            };

            using (var writer = new StreamWriter(path, false, Encoding.UTF8))
            using (var csv = new CsvWriter(writer, config))
            {
                foreach (KeyValuePair<uint, string> kv in dictionary)
                {
                    csv.WriteField($"0x{kv.Key:X8}");
                    csv.WriteField(kv.Value);
                    csv.NextRecord();
                }
            }
        }

        private async void grabNamesToolStripMenuItem_Click(object sender, EventArgs e)
        {
            await GrabNames(false);
        }

        private async void upackBinArchiveToolStripMenuItem_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "Select archive file";
                ofd.Filter = "Supported files (*.bin, *.lnk)|*.bin;*.lnk";
                if (ofd.ShowDialog() == DialogResult.OK)
                {
                    string binArchivePath = ofd.FileName;

                    if (!File.Exists(binArchivePath))
                        return;

                    string archiveName = Path.GetFileNameWithoutExtension(binArchivePath);
                    if (!archiveName.ToLower().StartsWith("archive"))
                    {
                        MessageBox.Show("Select correct bin archive with name like archive_00.bin (*.lnk)", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }

                    string rootDir = Path.GetDirectoryName(binArchivePath);
                    string unpackArchivePath = Path.Combine(rootDir, $"{archiveName}_extracted");

                    try
                    {
                        this.Cursor = Cursors.WaitCursor;
                        await Task.Run(() =>
                        {
                            LFMBParser lFMBParser = new LFMBParser();
                            lFMBParser.UnpackBinArchive(binArchivePath, unpackArchivePath);
                        });
                        MessageBox.Show("Unpacking completed successfully!", "Done", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"Error during unpacking: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    finally
                    {
                        this.Cursor = Cursors.Default;
                    }
                }
            }
        }

        private async void packBinArchiveToolStripMenuItem_Click(object sender, EventArgs e)
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "Select archive manifest file";
                ofd.Filter = "Manifest file |*.json";
                if (ofd.ShowDialog() == DialogResult.OK)
                {
                    string manifestArchivePath = ofd.FileName;

                    if (!File.Exists(manifestArchivePath))
                        return;

                    string rootDir = Path.GetDirectoryName(manifestArchivePath);

                    string packArchivePath = Path.Combine(rootDir, "Packed");
                    if (!Directory.Exists(packArchivePath))
                    {
                        Directory.CreateDirectory(packArchivePath);
                    }

                    try
                    {
                        this.Cursor = Cursors.WaitCursor;
                        await Task.Run(() =>
                        {
                            LFMBParser lFMBParser = new LFMBParser();
                            lFMBParser.PackBinArchive(manifestArchivePath, packArchivePath);
                        });
                        MessageBox.Show("Packing completed successfully!", "Done", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"Error during packing: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    finally
                    {
                        this.Cursor = Cursors.Default;
                    }
                }
            }
        }

        private async void unpackLocalesToolStripMenuItem_Click(object sender, EventArgs e)
        {
            using var fbd = new FolderBrowserDialog();
            if (fbd.ShowDialog() != DialogResult.OK)
            {
                return;
            }

            string selectedDir = fbd.SelectedPath;
            try
            {
                this.Cursor = Cursors.WaitCursor;
                await Task.Run(() =>
                {
                    BatchLangProcessor.ParseFromDir(selectedDir, selectedDir, SettingsService.Instance.Config.UseNewLangParser);
                });
                MessageBox.Show("Locales unpacked to CSV successfully!", "Done", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                this.Cursor = Cursors.Default;
            }
        }

        private async void packLocalesToolStripMenuItem_Click(object sender, EventArgs e)
        {
            using var fbd = new FolderBrowserDialog();
            if (fbd.ShowDialog() != DialogResult.OK)
            {
                return;
            }

            string selectedDir = fbd.SelectedPath;
            try
            {
                this.Cursor = Cursors.WaitCursor;
                await Task.Run(() =>
                {
                    BatchLangProcessor.ConvertToBinary(selectedDir, selectedDir, SettingsService.Instance.Config.UseNewLangParser);
                });
                MessageBox.Show("Locales converted to binary successfully!", "Done", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                this.Cursor = Cursors.Default;
            }
        }

        private async void extractAllToolStripMenuItem_Click(object sender, EventArgs e)
        {
            await ExtractFiles(true);
        }

        private void toolStripTextBox1_TextChanged(object sender, EventArgs e)
        {
            ShowFiles(filterBox.Text);
        }


        private async void grabAllMagicHeadersToolStripMenuItem_Click(object sender, EventArgs e)
        {
            await GrabNames(true);
        }

        private void SetTitle()
        {
            this.Invoke(new Action(() =>
            {
                if (string.IsNullOrEmpty(_currentlyOpenedFile))
                {
                    this.Text = "RDB Explorer";
                }
                else
                {
                    this.Text = $"RDB Explorer - {Path.GetFileName(_currentlyOpenedFile)}";
                }
            }));
        }

        private async void ExplolerForm_Load(object sender, EventArgs e)
        {
            SetTitle();
            exportWitchNameToolStripMenuItem.Checked = SettingsService.Instance.Config.ExportWithNames;
            useNewLanguageFileParserToolStripMenuItem.Checked = SettingsService.Instance.Config.UseNewLangParser;
            toolStripStatusLabel.Text = "Loading Dictionaries..";
            await LoadDictionariesAsync();
            toolStripStatusLabel.Text = "Done!";
        }

        private async Task LoadDictionariesAsync()
        {
            var config = SettingsService.Instance.Config;
            await Task.Run(() =>
            {
                TypeIDHelper.Instance.LoadNamesFromCsv(config.RDBNamesDatabasePath);
                KidsObjNameTypeIDHelper.Instance.Load(Path.Combine(AppDomain.CurrentDomain.BaseDirectory + "/Databases", "kidstypeinfodb.yml"));
                KidsObjNameTypeIDHelper.Instance.LoadProperties(Path.Combine(AppDomain.CurrentDomain.BaseDirectory + "/Databases", "all_properties.csv"));
                TextureMapService.Initialize(config.ModelsAndTextutesDatabasePath);
            });
        }

        private void g1TTexureToolToolStripMenuItem_Click(object sender, EventArgs e)
        {
            new G1ToolForm().Show();
        }


        private async void archiveList_MouseDoubleClick(object sender, MouseEventArgs e)
        {
            if (archiveList.SelectedIndices.Count == 0)
            {
                return;
            }

            int selectedIndex = archiveList.SelectedIndices[0];
            if (selectedIndex < 0 || selectedIndex >= _filteredDisplayList.Count)
            {
                return;
            }

            var item = _filteredDisplayList[selectedIndex];
            await AssetLauncher.OpenEntry(item, _archiveExploler);
        }

        private void PopulateTypeFilter()
        {
            if (_archiveExploler?.RDBEntries == null)
            {
                return;
            }
            typeFilterComboBox.Text = "Filter by Type";
            var uniqueTypes = _archiveExploler.RDBEntries.Select(e => e.TypeName ?? "Unknown").Distinct().OrderBy(t => t).ToArray();

            this.Invoke(new Action(() =>
            {
                typeFilterComboBox.Items.Clear();
                foreach (var type in uniqueTypes)
                {
                    typeFilterComboBox.Items.Add(type);
                }
            }));
        }

        private void typeFilterComboBox_ItemCheck(object sender, ItemCheckEventArgs e)
        {
            this.BeginInvoke(new Action(() =>
            {
                ShowFiles(filterBox.Text);
            }));
        }

        private void SelectAllItems()
        {
            if (archiveList.VirtualListSize == 0)
            {
                return;
            }

            archiveList.Focus();

            LVITEM lvi = new LVITEM();
            lvi.state = LVIS_SELECTED;
            lvi.stateMask = LVIS_SELECTED;

            SendMessage(archiveList.Handle, LVM_SETITEMSTATE, -1, ref lvi);
        }

        private void archiveList_KeyDown(object sender, KeyEventArgs e)
        {
            if (!e.Control && !e.Alt && !e.Shift &&
                ((e.KeyCode == Keys.Right && NavigateWithinSelectedG1T(1)) ||
                 (e.KeyCode == Keys.Left && NavigateWithinSelectedG1T(-1)) ||
                 (e.KeyCode == Keys.Down && NavigateInlineVertical(1)) ||
                 (e.KeyCode == Keys.Up && NavigateInlineVertical(-1))))
            {
                e.SuppressKeyPress = true;
                e.Handled = true;
                return;
            }
            if (e.Control && e.KeyCode == Keys.A)
            {
                SelectAllItems();
                e.SuppressKeyPress = true;
                e.Handled = true;
            }
        }

        private void infoToolStripMenuItem_Click(object sender, EventArgs e)
        {
            MessageBox.Show($"RDB Explorer - by MrIkso\n\nVersion {_version}");
        }

        private void RenameSelectedFile()
        {
            if (archiveList.SelectedIndices.Count == 0)
            {
                return;
            }

            int index = archiveList.SelectedIndices[0];
            var entry = _filteredDisplayList[index];

            string newName = Microsoft.VisualBasic.Interaction.InputBox(
                "Enter new name for this file:",
                "Rename File",
                entry.Name);

            if (!string.IsNullOrEmpty(newName) && newName != entry.Name)
            {
                TypeIDHelper.Instance.UpdateName(entry.FileKtid, newName);
                foreach (var item in _archiveExploler.RDBEntries.Where(e => e.FileKtid == entry.FileKtid))
                {
                    item.Name = newName;
                }
                archiveList.Invalidate();
            }
        }

        private void scriptViewerToolStripMenuItem_Click(object sender, EventArgs e)
        {
            new ScriptViewerForm().Show();
        }

        private void modelViewerToolStripMenuItem_Click(object sender, EventArgs e)
        {
            new ModelViewForm().Show();
        }

        private void useNewLanguageFileParserToolStripMenuItem_Click(object sender, EventArgs e)
        {
            ToggleSetting((ToolStripMenuItem)sender, val => SettingsService.Instance.Config.UseNewLangParser = val);
        }

        private void exportWitchToolStripMenuItem_Click(object sender, EventArgs e)
        {
            ToggleSetting((ToolStripMenuItem)sender, val => SettingsService.Instance.Config.ExportWithNames = val);
        }

        private void ToggleSetting(ToolStripMenuItem item, Action<bool> updateAction)
        {
            bool newState = !item.Checked;
            item.Checked = newState;
            updateAction(newState);
            SettingsService.Instance.Save();
        }

        private async void generateModelDatabaseToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (_archiveExploler == null)
            {
                return;
            }

            using var sfd = new SaveFileDialog();
            sfd.Filter = "JSON Files|*.json";
            sfd.FileName = "model_texture_map.json";
            string oldStatus = toolStripStatusLabel.Text;

            if (sfd.ShowDialog() == DialogResult.OK)
            {
                try
                {
                    this.Cursor = Cursors.WaitCursor;
                    archiveList.Enabled = false;
                    progressBarOperation.Style = ProgressBarStyle.Marquee;

                    toolStripStatusLabel.Text = "Initializing...";

                    var generator = new ModelDatabaseGenerator(_archiveExploler);

                    int totalDbs = _archiveExploler.RDBEntries.Count(e => (KTFileType)e.TypeInfoKtid == KTFileType.ObjectDatabaseFile);
                    progressBarOperation.Maximum = totalDbs;

                    var progress = new Progress<GeneratorProgress>(info =>
                    {
                        if (progressBarOperation.Style != ProgressBarStyle.Blocks)
                        {
                            progressBarOperation.Style = ProgressBarStyle.Blocks;
                        }

                        progressBarOperation.Value = info.Current;
                        toolStripStatusLabel.Text = info.Status;
                    });

                    await generator.GenerateAndSaveJson(sfd.FileName, progress);

                    MessageBox.Show("Model database successfully generated!", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Generation failed: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                finally
                {
                    this.Cursor = Cursors.Default;
                    archiveList.Enabled = true;
                    progressBarOperation.Style = ProgressBarStyle.Blocks;
                    progressBarOperation.Value = 0;
                    toolStripStatusLabel.Text = oldStatus;
                }
            }
        }

        private void preferencesToolStripMenuItem_Click(object sender, EventArgs e)
        {
            DialogResult result = new SettingsForm().ShowDialog();
            if (result == DialogResult.OK)
            {
                if (MessageBox.Show("Settings saved. Reload dictionaries now?", "Reload",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    _ = LoadDictionariesAsync();
                }
            }

        }

        private void hashCalculatorToolStripMenuItem_Click(object sender, EventArgs e)
        {
            new HashCalcForm().Show();
        }
    }
}