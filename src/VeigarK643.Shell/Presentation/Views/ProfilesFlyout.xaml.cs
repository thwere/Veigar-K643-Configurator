// Focus view "ProfilesFlyout" — presentation only.
// No logic, no event handlers, no ViewModel knowledge: everything is bound.
// The GPT that owns functionality supplies a DataContext (see CONTRACT.md).
using System.Windows.Controls;

namespace VeigarK643.Shell.Presentation.Views
{
    public partial class ProfilesFlyout : UserControl
    {
        public ProfilesFlyout() => InitializeComponent();

        public ItemsControl ProfilesItemsControlControl => ProfilesItemsControl;
    }
}