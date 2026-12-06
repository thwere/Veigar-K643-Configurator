// Focus view "Inspector" — presentation only.
// No logic, no event handlers, no ViewModel knowledge: everything is bound.
// The GPT that owns functionality supplies a DataContext (see CONTRACT.md).
using System.Windows.Controls;

namespace VeigarK643.Shell.Presentation.Views
{
    public partial class Inspector : UserControl
    {
        public Inspector() => InitializeComponent();

        public ItemsControl GroupsItemsControlControl => GroupsItemsControl;
    }
}