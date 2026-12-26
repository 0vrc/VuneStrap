using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

using Bloxstrap;
using Bloxstrap.Enums;
using Bloxstrap.Enums.FlagPresets;
using Bloxstrap.Resources;
using Bloxstrap.UI.Elements.Controls;
using Bloxstrap.UI.Elements.Dialogs;
using Bloxstrap.UI.Elements.Settings.Pages;
using Xunit;

using SettingsWindow = Bloxstrap.UI.Elements.Settings.MainWindow;

namespace VuneStrap.Tests
{
    public class FastFlagTests
    {
        private static void Run(Theme theme, int width, Action<SettingsWindow> test, int height = 680) => Ui.Run(() =>
        {
            App.Settings.Prop.Theme = theme;
            App.State.Prop.LastPage = null!;
            App.State.Prop.SettingsWindow = new() { Width = width, Height = height };

            var saved = App.FastFlags.Prop;
            App.FastFlags.Prop = new();

            var window = new SettingsWindow(false);

            try
            {
                Ui.Show(window);
                test(window);
            }
            finally
            {
                window.Hide();
                App.FastFlags.Prop = saved;
            }
        });

        private static T Open<T>(SettingsWindow window)
        {
            window.Navigate(typeof(T));
            Ui.Settle(600);
            return Assert.IsType<T>(window.RootFrame.Content);
        }

        private static void Call(object target, string method, params object?[] args) =>
            target.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(target, args);

        private static void Shot(SettingsWindow window, string name) => Assert.Empty(Ui.Capture(window, name));

        private static bool Shows(Page page, string text) =>
            Ui.Descendants<TextBlock>(page).Any(x => x.IsVisible && x.Text == text);

        [Theory, InlineData(Theme.Dark, 1000), InlineData(Theme.Light, 900)]
        public void Editor_lists_adds_deletes_and_explains_an_empty_table(Theme theme, int width) => Run(theme, width, window =>
        {
            var page = Open<FastFlagEditorPage>(window);
            var grid = (DataGrid)page.FindName("DataGrid");
            var search = (TextBox)page.FindName("SearchTextBox");

            Assert.True(Shows(page, Strings.Menu_FastFlagEditor_Empty));
            Shot(window, $"Flags-Empty-{theme}");

            App.FastFlags.SetValue("DFIntAaaVeryLongMadeUpFlagNameThatKeepsGoingUntilItHasToBeTrimmedSomewhereAlongTheWayToTheEnd", "1");
            App.FastFlags.SetValue("FStringAabLongValue", string.Join(";", Enumerable.Range(1000000, 30)));
            for (int i = 1; i <= 28; i++)
                App.FastFlags.SetValue($"FFlagMadeUp{i:00}", i % 2 == 0 ? "True" : "False");
            Call(page, "ReloadList");
            Ui.Settle();

            Call(page, "AddSingle", "FFlagAaaAdded", "True");
            Assert.Equal("True", App.FastFlags.GetValue("FFlagAaaAdded"));
            Assert.Equal(31, grid.Items.Count);

            grid.SelectedItem = grid.Items.Cast<Bloxstrap.Models.FastFlag>().Single(x => x.Name == "FFlagMadeUp01");
            Call(page, "DeleteButton_Click", page, new RoutedEventArgs());
            Assert.Null(App.FastFlags.GetValue("FFlagMadeUp01"));
            Assert.Equal(30, grid.Items.Count);

            grid.SelectedIndex = 2;
            grid.ScrollIntoView(grid.Items[0]);
            Ui.Settle();
            Assert.Equal(Visibility.Collapsed, Ui.Descendants<ScrollViewer>(grid).First().ComputedHorizontalScrollBarVisibility);
            Shot(window, $"Flags-Full-{theme}");

            // typing and then pressing Escape must not keep the text
            grid.CurrentCell = new DataGridCellInfo(grid.Items[2], grid.Columns[1]);
            Assert.True(grid.BeginEdit());
            Ui.Settle();
            var editor = Ui.Descendants<TextBox>(grid).Single();
            var name = ((Bloxstrap.Models.FastFlag)grid.Items[2]).Name;
            var value = App.FastFlags.GetValue(name);
            editor.Text = "typed then cancelled";
            editor.CaretIndex = editor.Text.Length;
            Shot(window, $"Flags-Editing-{theme}");
            grid.CancelEdit();
            Assert.Equal(value, App.FastFlags.GetValue(name));

            search.Text = "qwertyuiop";
            Ui.Settle();
            Assert.True(Shows(page, Strings.Menu_FastFlagEditor_NoMatches));
            Shot(window, $"Flags-NoMatch-{theme}");
        });

        [Fact]
        public void A_signature_preset_replaces_the_one_before_and_nothing_else()
        {
            var flags = new FastFlagManager();
            flags.SetValue("FFlagMadeUp", "True");
            flags.SetValue("FFlagDebugGraphicsPreferD3D11", "True");
            flags.SetPreset("Geometry.MeshLOD", 1); // like the mesh detail slider
            Assert.Null(flags.GetSignature());

            void Check(SignaturePreset preset, params string[] expected)
            {
                flags.SetSignature(preset);
                Assert.Equal(expected.Append("FFlagMadeUp=True").OrderBy(x => x), flags.Prop.Select(x => $"{x.Key}={x.Value}").OrderBy(x => x));
                Assert.Equal(preset, flags.GetSignature());
            }

            Check(SignaturePreset.Performance,
                "FFlagDebugGraphicsPreferVulkan=True", "FIntDebugForceMSAASamples=1", "FIntFRMMaxGrassDistance=100",
                "DFIntCSGLevelOfDetailSwitchingDistance=125", "DFIntCSGLevelOfDetailSwitchingDistanceL12=250", "DFIntCSGLevelOfDetailSwitchingDistanceL23=1000");
            Check(SignaturePreset.Balanced,
                "FFlagDebugGraphicsPreferVulkan=True", "FIntDebugForceMSAASamples=2", "FIntFRMMaxGrassDistance=150",
                "DFIntCSGLevelOfDetailSwitchingDistance=125", "DFIntCSGLevelOfDetailSwitchingDistanceL12=250", "DFIntCSGLevelOfDetailSwitchingDistanceL23=1000");
            Check(SignaturePreset.Quality, "FFlagDebugGraphicsPreferVulkan=True", "FIntDebugForceMSAASamples=2");

            flags.SetValue("FFlagDebugGraphicsPreferVulkan", "true"); // like in a file from somewhere else
            Assert.Equal(SignaturePreset.Quality, flags.GetSignature());

            flags.SetValue("FIntDebugForceMSAASamples", "4");
            Assert.Null(flags.GetSignature());
        }

        [Theory, InlineData(Theme.Dark, 1000), InlineData(Theme.Light, 900)]
        public void Signature_presets_show_what_they_set_and_follow_the_table(Theme theme, int width) => Run(theme, width, window =>
        {
            bool manager = App.Settings.Prop.UseFastFlagManager;

            try
            {
                App.Settings.Prop.UseFastFlagManager = false;
                App.FastFlags.SetSignature(SignaturePreset.Quality); // Roblox doesn't get it, so it doesn't count

                var page = Open<FastFlagEditorPage>(window);
                var grid = (DataGrid)page.FindName("DataGrid");
                var option = (OptionControl)page.FindName("SignatureOption");
                var buttons = Ui.Descendants<RadioButton>(option).ToList();

                string? Active() => (string?)buttons.SingleOrDefault(x => x.IsChecked == true)?.Content;
                string Table() => string.Join(" ", grid.Items.Cast<Bloxstrap.Models.FastFlag>().Select(x => $"{x.Name}={x.Value}"));

                void Click(string name)
                {
                    Call(buttons.Single(x => (string)x.Content == name), "OnClick");
                    Ui.Settle();
                    Assert.Equal(name, Active());
                }

                Assert.Equal(new[] { "Quality", "Balanced", "Performance" }, buttons.Select(x => x.Content));
                Assert.Null(Active());
                Assert.EndsWith("Choosing one turns them on.", option.Description);
                Shot(window, $"Signature-ManagerOff-{theme}");

                ((TextBox)page.FindName("SearchTextBox")).Text = "qwertyuiop";
                Click("Balanced");
                Assert.True(App.Settings.Prop.UseFastFlagManager);
                Assert.EndsWith("turns off edge smoothing.", option.Description);
                Assert.Equal("DFIntCSGLevelOfDetailSwitchingDistance=125 DFIntCSGLevelOfDetailSwitchingDistanceL12=250 DFIntCSGLevelOfDetailSwitchingDistanceL23=1000 FFlagDebugGraphicsPreferVulkan=True FIntDebugForceMSAASamples=2 FIntFRMMaxGrassDistance=150", Table());
                Shot(window, $"Signature-Balanced-{theme}");

                grid.SelectedIndex = 0;
                Call(page, "DeleteButton_Click", page, new RoutedEventArgs());
                Assert.Null(Active());
                Call(page, "AddSingle", "DFIntCSGLevelOfDetailSwitchingDistance", "125");
                Assert.Equal("Balanced", Active());

                grid.CurrentCell = new DataGridCellInfo(grid.Items.Cast<Bloxstrap.Models.FastFlag>().Single(x => x.Name == "FIntDebugForceMSAASamples"), grid.Columns[1]);
                Assert.True(grid.BeginEdit());
                Ui.Settle();
                Ui.Descendants<TextBox>(grid).Single().Text = "4";
                Assert.True(grid.CommitEdit());
                Assert.Null(Active());

                Click("Performance");
                Shot(window, $"Signature-Performance-{theme}");
                Click("Quality");
                Assert.Equal("FFlagDebugGraphicsPreferVulkan=True FIntDebugForceMSAASamples=2", Table());

                Open<FastFlagsPage>(window); // changes there count too
                App.FastFlags.SetPreset("Rendering.MSAA", "1");
                Open<FastFlagEditorPage>(window);
                Assert.Null(Active());
            }
            finally
            {
                App.Settings.Prop.UseFastFlagManager = manager;
            }
        });

        [Fact]
        public void Only_a_new_install_starts_with_Vulkan_and_2x() => Ui.Run(() =>
        {
            var saved = App.FastFlags.Prop;
            string file = App.FastFlags.FileLocation;
            string? before = File.Exists(file) ? File.ReadAllText(file) : null;

            try
            {
                App.FastFlags.Prop = new();
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                File.Delete(file);
                App.FastFlags.Load(false);

                Assert.Contains("\"FFlagDebugGraphicsPreferVulkan\": \"True\"", File.ReadAllText(file));
                Assert.Contains("\"FIntDebugForceMSAASamples\": \"2\"", File.ReadAllText(file));
                Assert.Equal(SignaturePreset.Quality, App.FastFlags.GetSignature());

                File.WriteAllText(file, "{\"FFlagDebugGraphicsPreferD3D11\":\"True\"}");
                App.FastFlags.Load(false);

                Assert.Equal("True", App.FastFlags.GetPreset("Rendering.Mode.D3D11"));
                Assert.Null(App.FastFlags.GetPreset("Rendering.Mode.Vulkan"));
                Assert.Null(App.FastFlags.GetPreset("Rendering.MSAA"));
            }
            finally
            {
                App.FastFlags.Prop = saved;
                File.Delete(file);

                if (before is not null)
                    File.WriteAllText(file, before);
            }
        });

        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void Nested_preset_rows_follow_their_switch_and_reset_can_be_undone(Theme theme) => Run(theme, 1000, window =>
        {
            var page = Open<FastFlagsPage>(window);

            OptionControl Row(string header) => Ui.Descendants<OptionControl>(page).Single(x => x.Header == header);
            ToggleButton Switch(string header) => Ui.Descendants<ToggleButton>(Row(header)).Single();

            foreach (var (parent, nested) in new[]
            {
                (Strings.Menu_FastFlags_MeshDetail_Header, Strings.Menu_FastFlags_MeshDetail_Level),
                (Strings.Menu_FastFlags_FRMQualityOverride_Title, Strings.Menu_FastFlags_FRMQualityOverride_Level)
            })
            {
                Assert.False(Row(nested).IsVisible);
                Switch(parent).IsChecked = true;
                Ui.Settle();
                Assert.True(Row(nested).IsVisible);
            }

            Shot(window, $"Flags-Nested-{theme}");

            var before = App.FastFlags.Prop.Count;
            Switch(Strings.Menu_FastFlags_Reset_Title).IsChecked = true;
            Ui.Settle();
            Assert.Empty(App.FastFlags.Prop);
            Assert.False(Row(Strings.Menu_FastFlags_MeshDetail_Level).IsVisible);
            Assert.True(Switch(Strings.Menu_FastFlags_Reset_Title).IsChecked);

            Switch(Strings.Menu_FastFlags_Reset_Title).IsChecked = false;
            Ui.Settle();
            Assert.Equal(before, App.FastFlags.Prop.Count);
            Assert.True(Row(Strings.Menu_FastFlags_MeshDetail_Level).IsVisible);
        }, height: 1000);

        [Theory, InlineData(Theme.Dark), InlineData(Theme.Light)]
        public void Add_dialog_explains_a_bad_name_instead_of_closing(Theme theme) => Ui.Run(() =>
        {
            App.Settings.Prop.Theme = theme;

            var dialog = new AddFastFlagDialog();
            Ui.Show(dialog);

            dialog.FlagNameTextBox.Text = "not a flag!";
            Call(dialog, "OKButton_Click", dialog, new RoutedEventArgs());

            Assert.True(dialog.IsVisible);
            Assert.Equal(MessageBoxResult.Cancel, dialog.Result);
            Assert.Equal("", string.Join("\n", Ui.Capture(dialog, $"Flags-BadName-{theme}")));

            dialog.FlagNameTextBox.Text = "FFlagFine";
            Call(dialog, "OKButton_Click", dialog, new RoutedEventArgs());
            Assert.Equal(MessageBoxResult.OK, dialog.Result);
        });
    }
}
