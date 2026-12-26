namespace Bloxstrap.UI.Elements.About.Pages
{
    /// <summary>
    /// Interaction logic for LicensesPage.xaml
    /// </summary>
    public partial class LicensesPage
    {
        public LicensesPage()
        {
            InitializeComponent();

            // the licenses ask for their full text to come with every copy, and a release is only the exe
            Texts.Text = String.Join("\n\n", new[] { "LICENSE", "LICENSE.Bloxstrap", "THIRD-PARTY-NOTICES.txt" }
                .Select(name => new StreamReader(Resource.GetStream(name)).ReadToEnd()));
        }
    }
}
