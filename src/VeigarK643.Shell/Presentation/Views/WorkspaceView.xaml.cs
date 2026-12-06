using System.Windows.Controls;
using System.Windows.Shapes;

namespace VeigarK643.Shell.Presentation.Views;

public partial class WorkspaceView : UserControl
{
    public WorkspaceView() => InitializeComponent();

    public StackPanel ToolRailHost => ToolbarHost;
    public Canvas KeyGlowCanvasControl => KeyGlowCanvas;
    public Canvas SelectionOverlayCanvasControl => SelectionOverlayCanvas;
    public Canvas KeyPressOverlayCanvasControl => KeyPressOverlayCanvas;
    public Canvas KeyHitboxCanvasControl => KeyHitboxCanvas;
    public Inspector InspectorViewControl => InspectorView;
    public ContentControl InspectorHostControl => InspectorHost;
    public TextBlock ToolStatusTextControl => ToolStatusText;
    public TextBlock ShortcutHintsTextControl => ShortcutHintsText;
    public Grid ModalOverlayControl => ModalOverlay;
    public ContentControl ModalContentHostControl => ModalContentHost;
}