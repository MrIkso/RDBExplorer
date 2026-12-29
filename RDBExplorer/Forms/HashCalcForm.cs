using RDBExplorer.Utils;
using System.Globalization;
using System.Text;

namespace RDBExplorer.Forms
{
    public partial class HashCalcForm : Form
    {
        private const int MultiTabHeight = 500;

        private readonly string[] _hashAlgorithms = ["Hash File", "Hash Property"];
        private readonly int _startingHeight;

        public HashCalcForm()
        {
            InitializeComponent();

            _startingHeight = Height;
            InitializeAlgorithms();

            MultiOutputTypeCombo.SelectedIndex = 0;
            GenerateHash();
            GenerateHashes();
        }

        private void InitializeAlgorithms()
        {
            SingleAlgCombo.Items.AddRange(_hashAlgorithms);
            MultiAlgCombo.Items.AddRange(_hashAlgorithms);
            SingleAlgCombo.SelectedIndex = 0;
            MultiAlgCombo.SelectedIndex = 0;
        }

        private void InputTextBox_TextChanged(object sender, EventArgs e)
        {
            GenerateHash();
        }

        private void GenerateHash()
        {
            HashResult result = GenerateHash(SingleAlgCombo.SelectedIndex, InputTextBox.Text, LowercaseCheckBox.Checked, UppercaseCheckBox.Checked);
            HashHexTextBox.Text = result.Hex;
            HashSignedTextBox.Text = result.Signed;
            HashUnsignedTextBox.Text = result.Unsigned;
        }


        private void GenerateHashes()
        {
            var output = new StringBuilder();

            foreach (string input in MultiInputTextBox.Lines)
            {
                HashResult result = GenerateHash(MultiAlgCombo.SelectedIndex, input, LowercaseCheckBox.Checked, UppercaseCheckBox.Checked);
                string value = MultiOutputTypeCombo.SelectedIndex switch
                {
                    1 => result.Signed,
                    2 => result.Unsigned,
                    _ => result.Hex
                };

                if (output.Length > 0)
                {
                    output.AppendLine();
                }

                output.Append(value);
            }

            MultiOutputTextBox.Text = output.ToString();
        }

        private static HashResult GenerateHash(int algorithmIndex, string input, bool lowercase, bool uppercase)
        {
            input = input.Trim();
            if (lowercase)
            {
                input = input.ToLowerInvariant();
            }
            else if (uppercase)
            {
                input = input.ToUpperInvariant();
            }

            if (input.Length == 0)
            {
                return default;
            }

            uint hash;
            if (algorithmIndex == 0)
            {
                if (!Path.HasExtension(input))
                {
                    return default;
                }

                hash = KTGLHasher.HashFile(input);
            }
            else if (algorithmIndex == 1)
            {
                hash = KTGLHasher.Hash(input);
            }
            else
            {
                return default;
            }

            unchecked
            {
                return new HashResult(
                    "0x" + hash.ToString("X8", CultureInfo.InvariantCulture),
                    ((int)hash).ToString(CultureInfo.InvariantCulture),
                    hash.ToString(CultureInfo.InvariantCulture));
            }
        }

        private void SingleAlgCombo_SelectedIndexChanged(object sender, EventArgs e)
        {
            GenerateHash();
        }

        private void MainTabControl_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (MainTabControl.SelectedTab == SingleTabPage)
            {
                if (Height == MultiTabHeight)
                {
                    Height = _startingHeight;
                }
            }
            else if (Height == _startingHeight)
            {
                Height = MultiTabHeight;
            }
        }

        private void MultiAlgCombo_SelectedIndexChanged(object sender, EventArgs e)
        {
            GenerateHashes();
        }

        private void MultiOutputTypeCombo_SelectedIndexChanged(object sender, EventArgs e)
        {
            GenerateHashes();
        }

        private void MultiInputTextBox_TextChanged(object sender, EventArgs e)
        {
            GenerateHashes();
        }

        private void LowercaseCheckBox_CheckedChanged(object sender, EventArgs e)
        {
            if (LowercaseCheckBox.Checked)
            {
                UppercaseCheckBox.Checked = false;
            }

            RefreshHashes();
        }

        private void UppercaseCheckBox_CheckedChanged(object sender, EventArgs e)
        {
            if (UppercaseCheckBox.Checked)
            {
                LowercaseCheckBox.Checked = false;
            }

            RefreshHashes();
        }

        private void RefreshHashes()
        {
            GenerateHash();
            GenerateHashes();
        }

        private readonly record struct HashResult(string Hex, string Signed, string Unsigned);
    }
}
