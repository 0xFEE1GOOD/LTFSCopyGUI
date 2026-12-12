Imports System
Imports System.Collections.Generic
Imports System.Drawing
Imports System.Linq
Imports System.Reflection
Imports System.Runtime.CompilerServices
Imports System.Runtime.InteropServices
Imports System.Windows.Forms

''' <summary>
''' The look shared by LTFSCopyGUI and LTFSCatalog. This one source file is linked into both projects.
''' Interface text uses Segoe UI 10 pt, and read-only consoles and logs use Consolas 10 pt. Menus, tool bars and status
''' bars are flat and use the same accent hover as ModernCommandBar; lists and trees are drawn in the Explorer style.
''' Layouts are left alone. Only fonts in the old default faces (SimSun, MS Sans Serif) are replaced: a font picked
''' on purpose stays.
''' </summary>
Friend NotInheritable Class UiStyle
    Private Sub New()
    End Sub

    Public Const FontSize As Single = 10.0F
    Private Const LegacySize As Single = 9.0F

    ' SimSun is the old default of both apps (its Chinese names are spelled with ChrW so this file stays ASCII).
    Private Shared ReadOnly LegacyFaces As String() = {"SimSun", ChrW(&H5B8B) & ChrW(&H4F53), "SimSun-ExtB", "NSimSun",
        ChrW(&H65B0) & ChrW(&H5B8B) & ChrW(&H4F53), "Microsoft Sans Serif", "MS Sans Serif", "MS Shell Dlg", "MS Shell Dlg 2"}

    Private Shared ReadOnly Gate As New Object()
    Private Shared _ui As Font
    Private Shared _mono As Font
    Private Shared ReadOnly FontCache As New Dictionary(Of String, Font)(StringComparer.Ordinal)
    Private Shared ReadOnly Hooked As New ConditionalWeakTable(Of Form, Object)()

    ''' <summary>Segoe UI 10 pt (or the system message font where Segoe UI is missing). Shared: never dispose it.</summary>
    Public Shared ReadOnly Property UiFont As Font
        Get
            SyncLock Gate
                If _ui Is Nothing Then _ui = MakeFont("Segoe UI", SystemFonts.MessageBoxFont.FontFamily.Name)
                Return _ui
            End SyncLock
        End Get
    End Property

    ''' <summary>Consolas 10 pt (or the generic monospace font). Shared: never dispose it.</summary>
    Public Shared ReadOnly Property MonoFont As Font
        Get
            SyncLock Gate
                If _mono Is Nothing Then _mono = MakeFont("Consolas", FontFamily.GenericMonospace.Name)
                Return _mono
            End SyncLock
        End Get
    End Property

    ''' <summary>A new copy of the interface font, owned by the caller.</summary>
    Public Shared Function NewUiFont() As Font
        Return New Font(UiFont.FontFamily, FontSize, FontStyle.Regular, GraphicsUnit.Point)
    End Function

    ''' <summary>A new copy of the console font, owned by the caller.</summary>
    Public Shared Function NewMonoFont() As Font
        Return New Font(MonoFont.FontFamily, FontSize, FontStyle.Regular, GraphicsUnit.Point)
    End Function

    Private Shared Function MakeFont(face As String, fallback As String) As Font
        Dim f As New Font(face, FontSize, FontStyle.Regular, GraphicsUnit.Point)
        If String.Equals(f.Name, face, StringComparison.OrdinalIgnoreCase) Then Return f
        f.Dispose()
        Return New Font(fallback, FontSize, FontStyle.Regular, GraphicsUnit.Point)
    End Function

    ''' <summary>True for the old default faces that the shared fonts replace.</summary>
    Public Shared Function IsLegacyFace(f As Font) As Boolean
        If f Is Nothing Then Return False
        For Each n As String In LegacyFaces
            If String.Equals(f.Name, n, StringComparison.OrdinalIgnoreCase) OrElse
               String.Equals(f.OriginalFontName, n, StringComparison.OrdinalIgnoreCase) Then Return True
        Next
        Return False
    End Function

    ''' <summary>The replacement for an old-face font: same style, size kept relative to the old 9 pt default.</summary>
    Private Shared Function Swap(old As Font, baseFont As Font, mono As Boolean) As Font
        Dim size As Single = baseFont.SizeInPoints
        Dim oldSize As Single = old.SizeInPoints
        If Math.Abs(oldSize - LegacySize) > 0.5F Then size = CSng(Math.Round(size * oldSize / LegacySize * 4.0F) / 4.0F)
        Dim family As FontFamily = If(mono, MonoFont.FontFamily, baseFont.FontFamily)
        Dim key As String = family.Name & "|" & size.ToString(System.Globalization.CultureInfo.InvariantCulture) & "|" & CInt(old.Style).ToString()
        SyncLock Gate
            Dim f As Font = Nothing
            If Not FontCache.TryGetValue(key, f) Then
                f = New Font(family, size, old.Style, GraphicsUnit.Point)
                FontCache(key) = f
            End If
            Return f
        End SyncLock
    End Function

    ''' <summary>
    ''' Styles a form and everything in it. Safe to call more than once; it runs again when the form loads, which
    ''' catches controls created in code after InitializeComponent.
    ''' </summary>
    Public Shared Sub Apply(form As Form, Optional baseFont As Font = Nothing)
        If form Is Nothing Then Return
        If baseFont Is Nothing Then baseFont = UiFont
        If Not TypeOf ToolStripManager.Renderer Is FlatRenderer Then ToolStripManager.Renderer = New FlatRenderer()
        Restyle(form, baseFont)
        SyncLock Hooked
            Dim seen As Object = Nothing
            If Hooked.TryGetValue(form, seen) Then Return
            Hooked.Add(form, baseFont)
        End SyncLock
        AddHandler form.Load, Sub(s, e) OnLoaded(form, baseFont)
        KeepPinned(form)
    End Sub

    Private Shared Sub Restyle(form As Form, baseFont As Font)
        If IsLegacyFace(form.Font) Then form.Font = baseFont
        StyleChildren(form, baseFont)
        If form.ContextMenuStrip IsNot Nothing Then StyleStrip(form.ContextMenuStrip, baseFont)
        ' Context menus that are only shown from code sit in fields, not in the control tree.
        Dim t As Type = form.GetType()
        While t IsNot Nothing AndAlso t IsNot GetType(Form)
            For Each fi As FieldInfo In t.GetFields(BindingFlags.Instance Or BindingFlags.Public Or BindingFlags.NonPublic Or BindingFlags.DeclaredOnly)
                If GetType(ToolStrip).IsAssignableFrom(fi.FieldType) Then
                    Dim ts As ToolStrip = TryCast(fi.GetValue(form), ToolStrip)
                    If ts IsNot Nothing Then StyleStrip(ts, baseFont)
                End If
            Next
            t = t.BaseType
        End While
    End Sub

    Private Shared Sub StyleChildren(parent As Control, baseFont As Font)
        For Each c As Control In parent.Controls
            StyleControl(c, baseFont)
            If Not TypeOf c Is ToolStrip Then StyleChildren(c, baseFont)
        Next
    End Sub

    Private Shared Sub StyleControl(c As Control, baseFont As Font)
        Dim strip As ToolStrip = TryCast(c, ToolStrip)
        If strip IsNot Nothing Then
            StyleStrip(strip, baseFont)
            Return
        End If
        Dim box As TextBoxBase = TryCast(c, TextBoxBase)
        If IsLegacyFace(c.Font) Then
            c.Font = Swap(c.Font, baseFont, box IsNot Nothing AndAlso box.Multiline)
        ElseIf box IsNot Nothing AndAlso box.Multiline AndAlso box.ReadOnly AndAlso c.Parent IsNot Nothing AndAlso c.Font.Equals(c.Parent.Font) Then
            ' a read-only multi-line box is a log or console: monospace, like the SCSI console
            c.Font = Swap(c.Font, baseFont, True)
        End If
        If c.ContextMenuStrip IsNot Nothing Then StyleStrip(c.ContextMenuStrip, baseFont)
        If TypeOf c Is ListView OrElse TypeOf c Is TreeView Then StyleView(c)
        ' LTFSCopyGUI's command bar is transparent and sits in the menu bar's row: give it the menu bar's white
        If c.GetType().Name = "ModernCommandBar" Then c.BackColor = SystemColors.Window
    End Sub

    ' ---- text that no longer fits: layouts were drawn for SimSun 9 pt ---------------------------------------------

    ''' <summary>
    ''' The style's pass when a form loads, after layout and DPI scaling: styles controls added in code, then makes
    ''' clipped captions fit. A fixed-size button, check box or label is widened into free space beside it; when there
    ''' is none, only that control's font steps down (to 9 pt at most). An auto-sized one that now overlaps a neighbour
    ''' steps down the same way.
    ''' </summary>
    Public Shared Sub OnLoaded(form As Form, Optional baseFont As Font = Nothing)
        If form Is Nothing Then Return
        If baseFont Is Nothing Then baseFont = UiFont
        Restyle(form, baseFont)
        Try
            FitTexts(form)
            AlignCommandBar(form)
            Dim pins As PinSet = Nothing
            If Pinned.TryGetValue(form, pins) Then MeasurePins(form, pins, 96.0F / form.DeviceDpi)
        Catch
            ' cosmetic only
        End Try
    End Sub

    ' ---- controls pinned to the right or bottom edge, or centred, when the screen scaling changes -----------------
    ' A remote desktop reconnect can switch the session to another screen size and scaling and back. Windows then
    ' resizes a maximised window first and announces the new scaling afterwards. WinForms answers by scaling the
    ' controls, although the window itself does not scale, and measures the gaps of anchored controls against that
    ' mismatch. The gaps stay wrong (the writer's tree, list and chart moved off the screen and covered the menu) and
    ' each further switch adds to it. So the gaps are measured just before WinForms scales, while they are right, and
    ' put back once it is done. Everything here is caught: a layout must never stop a running write.

    ''' <summary>The pinned controls of one window, with their gaps to the parent's edges (left, top, right, bottom)
    ''' and the distance of their middle from the parent's (across, down), in 96-dpi units.</summary>
    Private NotInheritable Class PinSet
        Public ReadOnly Gaps As New Dictionary(Of Control, Single())()
        ''' <summary>The fixed column widths, then row heights, of table layouts (-1 = not fixed). WinForms scales a fixed
        ''' column by its width on the screen, which is wrong for one stretched over the rest of the table.</summary>
        Public ReadOnly Tables As New Dictionary(Of TableLayoutPanel, Single())()
        ''' <summary>The scaling changed and the gaps are not (all) back yet; do not measure them now.</summary>
        Public Pending As Boolean
        ''' <summary>The window was minimised, or too small for the gaps: try again when its size changes.</summary>
        Public Retry As Boolean
    End Class

    Private Shared ReadOnly Pinned As New ConditionalWeakTable(Of Form, PinSet)()

    Private Shared Sub KeepPinned(form As Form)
        Dim pins As New PinSet()
        Pinned.Add(form, pins)
        ' raised before WinForms scales the controls
        AddHandler form.DpiChanged,
            Sub(s, e)
                If e.DeviceDpiNew = e.DeviceDpiOld Then Return
                Try
                    If Not pins.Pending AndAlso form.WindowState <> FormWindowState.Minimized Then MeasurePins(form, pins, 96.0F / e.DeviceDpiOld)
                    pins.Pending = True
                    form.BeginInvoke(Sub() PutBack(form, pins))
                Catch
                    ' cosmetic only
                End Try
            End Sub
        AddHandler form.SizeChanged,
            Sub(s, e)
                If Not pins.Retry OrElse form.WindowState = FormWindowState.Minimized Then Return
                pins.Retry = False
                Try
                    form.BeginInvoke(Sub() PutBack(form, pins))
                Catch
                    ' cosmetic only
                End Try
            End Sub
    End Sub

    ''' <summary>Layout panels place their children themselves.</summary>
    Private Shared Function PlacesChildren(parent As Control) As Boolean
        Return TypeOf parent Is TableLayoutPanel OrElse TypeOf parent Is FlowLayoutPanel OrElse TypeOf parent Is ToolStrip
    End Function

    Private Shared Function IsPinned(c As Control) As Boolean
        Return c.Dock = DockStyle.None AndAlso c.Anchor <> (AnchorStyles.Top Or AnchorStyles.Left)
    End Function

    Private Shared Function Stretches(c As Control, sideA As AnchorStyles, sideB As AnchorStyles) As Boolean
        Return (c.Anchor And sideA) <> 0 AndAlso (c.Anchor And sideB) <> 0
    End Function

    Private Shared Sub MeasurePins(parent As Control, pins As PinSet, toLogical As Single)
        If TypeOf parent Is ToolStrip Then Return
        Dim table As TableLayoutPanel = TryCast(parent, TableLayoutPanel)
        If table IsNot Nothing Then
            pins.Tables(table) = table.ColumnStyles.Cast(Of ColumnStyle)().Select(Function(x) If(x.SizeType = SizeType.Absolute, x.Width * toLogical, -1.0F)).Concat(
                                 table.RowStyles.Cast(Of RowStyle)().Select(Function(x) If(x.SizeType = SizeType.Absolute, x.Height * toLogical, -1.0F))).ToArray()
        End If
        Dim room As Rectangle = parent.DisplayRectangle
        For Each c As Control In parent.Controls
            If Not PlacesChildren(parent) AndAlso IsPinned(c) Then
                ' squeezed to nothing (or to its minimum) by a small window: its gaps say nothing, keep the ones known
                Dim squeezed As Boolean = (Stretches(c, AnchorStyles.Left, AnchorStyles.Right) AndAlso c.Width <= c.MinimumSize.Width) OrElse
                                          (Stretches(c, AnchorStyles.Top, AnchorStyles.Bottom) AndAlso c.Height <= c.MinimumSize.Height)
                If Not squeezed Then pins.Gaps(c) = {(c.Left - room.Left) * toLogical, (c.Top - room.Top) * toLogical,
                                                     (room.Right - c.Right) * toLogical, (room.Bottom - c.Bottom) * toLogical,
                                                     (c.Left + c.Right - room.Left - room.Right) / 2.0F * toLogical,
                                                     (c.Top + c.Bottom - room.Top - room.Bottom) / 2.0F * toLogical}
            End If
            If c.HasChildren Then MeasurePins(c, pins, toLogical)
        Next
    End Sub

    Private Shared Sub PutBack(form As Form, pins As PinSet)
        Try
            If form.IsDisposed OrElse Not form.IsHandleCreated OrElse Not pins.Pending Then Return
            Dim fits As Boolean = form.WindowState <> FormWindowState.Minimized AndAlso PutBackIn(form, pins, form.DeviceDpi / 96.0F)
            pins.Pending = Not fits
            pins.Retry = Not fits
        Catch
            pins.Pending = False ' cosmetic only
        End Try
    End Sub

    ''' <summary>Parents first: their size decides where the children go. False when a control had no room.</summary>
    Private Shared Function PutBackIn(parent As Control, pins As PinSet, scale As Single) As Boolean
        If TypeOf parent Is ToolStrip Then Return True
        Dim fits As Boolean = True
        Dim placed As Boolean = PlacesChildren(parent)
        Dim table As TableLayoutPanel = TryCast(parent, TableLayoutPanel)
        Dim fixedSizes As Single() = Nothing
        parent.SuspendLayout() ' no layout by the old gaps in between
        Try
            If table IsNot Nothing AndAlso pins.Tables.TryGetValue(table, fixedSizes) AndAlso fixedSizes.Length = table.ColumnStyles.Count + table.RowStyles.Count Then
                For i As Integer = 0 To fixedSizes.Length - 1
                    If fixedSizes(i) < 0.0F Then Continue For
                    If i < table.ColumnStyles.Count Then
                        table.ColumnStyles(i).Width = fixedSizes(i) * scale
                    Else
                        table.RowStyles(i - table.ColumnStyles.Count).Height = fixedSizes(i) * scale
                    End If
                Next
            End If
            For Each c As Control In parent.Controls
                Dim gap As Single() = Nothing
                If Not placed AndAlso IsPinned(c) AndAlso pins.Gaps.TryGetValue(c, gap) Then
                    Dim room As Rectangle = parent.DisplayRectangle
                    Dim r As Rectangle = c.Bounds
                    If (c.Anchor And AnchorStyles.Right) <> 0 Then
                        Dim right As Integer = room.Right - CInt(gap(2) * scale)
                        If (c.Anchor And AnchorStyles.Left) <> 0 Then r.X = room.Left + CInt(gap(0) * scale) Else r.X = right - r.Width
                        r.Width = right - r.X
                    ElseIf (c.Anchor And AnchorStyles.Left) = 0 Then
                        r.X = CInt((room.Left + room.Right) / 2.0F + gap(4) * scale - r.Width / 2.0F)
                    End If
                    If (c.Anchor And AnchorStyles.Bottom) <> 0 Then
                        Dim bottom As Integer = room.Bottom - CInt(gap(3) * scale)
                        If (c.Anchor And AnchorStyles.Top) <> 0 Then r.Y = room.Top + CInt(gap(1) * scale) Else r.Y = bottom - r.Height
                        r.Height = bottom - r.Y
                    ElseIf (c.Anchor And AnchorStyles.Top) = 0 Then
                        r.Y = CInt((room.Top + room.Bottom) / 2.0F + gap(5) * scale - r.Height / 2.0F)
                    End If
                    If r.Width <= 0 OrElse r.Height <= 0 Then
                        fits = False
                    ElseIf r <> c.Bounds Then
                        ' WinForms keeps the old (wrong) gap of a control that ends past its parent's edge, which rounding can
                        ' cause by a pixel: put it inside first
                        If r.Right > room.Right OrElse r.Bottom > room.Bottom Then
                            c.Location = New Point(Math.Min(r.X, room.Right - c.Width), Math.Min(r.Y, room.Bottom - c.Height))
                        End If
                        c.Bounds = r
                    End If
                End If
            Next
        Finally
            parent.ResumeLayout(True)
        End Try
        For Each c As Control In parent.Controls
            If c.HasChildren AndAlso Not PutBackIn(c, pins, scale) Then fits = False
        Next
        Return fits
    End Function

    ''' <summary>
    ''' LTFSCopyGUI's command bar sits in the menu bar's row but is a little taller; the menu bar grows to the same
    ''' bottom edge so the white row has no notch (only when nothing else starts in between).
    ''' </summary>
    Private Shared Sub AlignCommandBar(form As Form)
        For Each bar As Control In form.Controls
            If bar.GetType().Name <> "ModernCommandBar" Then Continue For
            For Each m As MenuStrip In form.Controls.OfType(Of MenuStrip)()
                If m.Dock <> DockStyle.Top OrElse Not m.Bounds.IntersectsWith(bar.Bounds) OrElse bar.Bottom <= m.Bottom Then Continue For
                Dim band As New Rectangle(0, m.Bottom, form.ClientSize.Width, bar.Bottom - m.Bottom)
                If form.Controls.Cast(Of Control)().Any(Function(o) o IsNot bar AndAlso o IsNot m AndAlso o.Bounds.IntersectsWith(band)) Then Continue For
                m.MinimumSize = New Size(0, bar.Bottom - m.Top)
            Next
        Next
    End Sub

    Private Shared Sub FitTexts(parent As Control)
        FitButtonRows(parent) ' before FitOne: a row that fits after this is left alone there
        For Each c As Control In parent.Controls
            If TypeOf c Is ToolStrip OrElse TypeOf c Is TextBoxBase OrElse TypeOf c Is ListControl Then Continue For
            If TypeOf c Is ButtonBase OrElse TypeOf c Is Label Then FitOne(c)
            If c.HasChildren Then FitTexts(c)
        Next
    End Sub

    Private Shared Sub FitOne(c As Control)
        Dim text As String = c.Text
        If String.IsNullOrEmpty(text) OrElse text.IndexOf(ControlChars.Lf) >= 0 OrElse c.Width < 4 OrElse c.Parent Is Nothing Then Return
        Dim b As ButtonBase = TryCast(c, ButtonBase)
        If b IsNot Nothing AndAlso b.Image IsNot Nothing Then Return
        Dim lbl As Label = TryCast(c, Label)
        If lbl IsNot Nothing AndAlso (lbl.AutoEllipsis OrElse lbl.Image IsNot Nothing) Then Return
        ' layout panels and docking place the control themselves: there only the font may change
        Dim placed As Boolean = c.Dock <> DockStyle.None OrElse TypeOf c.Parent Is TableLayoutPanel OrElse TypeOf c.Parent Is FlowLayoutPanel
        If c.AutoSize Then
            If Not placed AndAlso Overlaps(c, c.Bounds) Then StepDown(c, Function(f) Not Overlaps(c, c.Bounds))
            Return
        End If
        Dim need As Integer = NeededWidth(c, c.Font)
        If need <= c.Width Then Return
        If placed Then
            StepDown(c, Function(f) NeededWidth(c, f) <= c.Width)
            Return
        End If
        Dim grow As Integer = need - c.Width
        Dim rightAnchored As Boolean = (c.Anchor And AnchorStyles.Right) <> 0 AndAlso (c.Anchor And AnchorStyles.Left) = 0
        Dim tryRects As Rectangle() = {
            New Rectangle(If(rightAnchored, c.Left - grow, c.Left), c.Top, need, c.Height),
            New Rectangle(If(rightAnchored, c.Left, c.Left - grow), c.Top, need, c.Height),
            New Rectangle(c.Left - grow \ 2, c.Top, need, c.Height)}
        Dim room As Rectangle = c.Parent.ClientRectangle
        For Each r As Rectangle In tryRects
            If room.Contains(r) AndAlso Not Overlaps(c, r) Then
                c.Bounds = r
                Return
            End If
        Next
        StepDown(c, Function(f) NeededWidth(c, f) <= c.Width)
    End Sub

    ''' <summary>
    ''' Buttons side by side share one look. When a caption in such a row does not fit, the row is laid out again
    ''' left to right, each button as wide as its caption needs (gaps between 3 px and the row's own, all at 96 dpi);
    ''' when the row is too short for that, every button of the row steps down together by half points (to 9 pt at
    ''' most). One button alone with a smaller font looked wrong (LTFSConfigurator in the main window). Rows of
    ''' right-anchored buttons, and rows sharing their stretch with other controls, are left to FitOne.
    ''' </summary>
    Private Shared Sub FitButtonRows(parent As Control)
        If TypeOf parent Is TableLayoutPanel OrElse TypeOf parent Is FlowLayoutPanel Then Return
        Dim candidates As New List(Of Button)
        For Each c As Control In parent.Controls
            Dim b As Button = TryCast(c, Button)
            If b Is Nothing OrElse b.AutoSize OrElse b.Dock <> DockStyle.None OrElse b.Image IsNot Nothing Then Continue For
            If String.IsNullOrEmpty(b.Text) OrElse b.Text.IndexOf(ControlChars.Lf) >= 0 Then Continue For
            If (b.Anchor And AnchorStyles.Right) <> 0 AndAlso (b.Anchor And AnchorStyles.Left) = 0 Then Continue For
            candidates.Add(b)
        Next
        While candidates.Count > 1
            Dim seed As Button = candidates(0)
            Dim tolerance As Integer = 2 * seed.DeviceDpi \ 96
            Dim row As List(Of Button) = candidates.Where(Function(b) Math.Abs(b.Top - seed.Top) <= tolerance AndAlso
                                                                      Math.Abs(b.Height - seed.Height) <= tolerance).
                                                    OrderBy(Function(b) b.Left).ToList()
            candidates.RemoveAll(Function(b) row.Contains(b))
            If row.Count > 1 Then FitRow(parent, row)
        End While
    End Sub

    Private Shared Sub FitRow(parent As Control, row As List(Of Button))
        If row.All(Function(b) NeededWidth(b, b.Font) <= b.Width) Then Return
        Dim n As Integer = row.Count
        Dim dpi As Integer = row(0).DeviceDpi
        Dim minGap As Integer = 3 * dpi \ 96
        Dim margin As Integer = 6 * dpi \ 96
        Dim first As Button = row(0)
        Dim last As Button = row(n - 1)
        Dim span As Integer = Math.Max(parent.ClientRectangle.Right - margin - first.Left, last.Right - first.Left)
        Dim top As Integer = row.Min(Function(b) b.Top)
        Dim band As New Rectangle(first.Left, top, span, row.Max(Function(b) b.Bottom) - top)
        For Each o As Control In parent.Controls
            Dim ob As Button = TryCast(o, Button)
            If ob IsNot Nothing AndAlso row.Contains(ob) Then Continue For
            If o.Bounds.IntersectsWith(band) AndAlso Not o.Bounds.Contains(band) Then Return ' not the row's own stretch
        Next
        Dim ownGap As Integer = Math.Max(minGap, (last.Right - first.Left - row.Sum(Function(b) b.Width)) \ (n - 1))
        Dim size As Single = row.Max(Function(b) b.Font.SizeInPoints)
        While size >= LegacySize - 0.01F
            Dim fonts As Font() = row.Select(Function(b) If(Math.Abs(b.Font.SizeInPoints - size) < 0.01F, b.Font, Sized(b.Font, size))).ToArray()
            Dim needs As Integer() = Enumerable.Range(0, n).Select(Function(i) NeededWidth(row(i), fonts(i))).ToArray()
            For Each keepWidth As Boolean In {True, False} ' designer widths first; then buttons as narrow as their captions
                Dim widths As Integer() = Enumerable.Range(0, n).Select(Function(i) If(keepWidth, Math.Max(row(i).Width, needs(i)), needs(i))).ToArray()
                Dim free As Integer = span - widths.Sum()
                If free < minGap * (n - 1) Then Continue For
                Dim gap As Integer = Math.Min(ownGap, free \ (n - 1))
                Dim x As Integer = first.Left
                For i As Integer = 0 To n - 1
                    row(i).Font = fonts(i)
                    row(i).SetBounds(x, row(i).Top, widths(i), row(i).Height)
                    x += widths(i) + gap
                Next
                Return
            Next
            size -= 0.5F
        End While
    End Sub

    ''' <summary>Steps the control's font down by half points until it fits, stopping at the old 9 pt size.</summary>
    Private Shared Sub StepDown(c As Control, fits As Func(Of Font, Boolean))
        Dim size As Single = c.Font.SizeInPoints - 0.5F
        While size >= LegacySize - 0.01F
            Dim f As Font = Sized(c.Font, size)
            c.Font = f
            If fits(f) Then Return
            size -= 0.5F
        End While
    End Sub

    Private Shared Function Sized(old As Font, size As Single) As Font
        Dim key As String = old.FontFamily.Name & "|" & size.ToString(System.Globalization.CultureInfo.InvariantCulture) & "|" & CInt(old.Style).ToString()
        SyncLock Gate
            Dim f As Font = Nothing
            If Not FontCache.TryGetValue(key, f) Then
                f = New Font(old.FontFamily, size, old.Style, GraphicsUnit.Point)
                FontCache(key) = f
            End If
            Return f
        End SyncLock
    End Function

    Private Shared Function Overlaps(c As Control, r As Rectangle) As Boolean
        For Each s As Control In c.Parent.Controls
            If s IsNot c AndAlso s.Bounds.IntersectsWith(r) AndAlso Not s.Bounds.Contains(r) Then Return True
        Next
        Return False
    End Function

    Private Shared Function NeededWidth(c As Control, f As Font) As Integer
        Dim w As Integer = TextRenderer.MeasureText(c.Text, f, New Size(Integer.MaxValue, Integer.MaxValue), TextFormatFlags.SingleLine).Width
        Dim dpi As Integer = c.DeviceDpi
        If TypeOf c Is CheckBox OrElse TypeOf c Is RadioButton Then
            Dim cb As CheckBox = TryCast(c, CheckBox)
            If cb Is Nothing OrElse cb.Appearance = Appearance.Normal Then Return w + 20 * dpi \ 96
        End If
        If TypeOf c Is ButtonBase Then Return w + c.Padding.Horizontal + 10 * dpi \ 96
        Return w + c.Padding.Horizontal + 2 * dpi \ 96
    End Function

    ' ---- the other program and the shortcut list (the same in both programs) ------------------------------------

    <DllImport("user32.dll")>
    Private Shared Function SetForegroundWindow(hWnd As IntPtr) As Boolean
    End Function

    <DllImport("user32.dll")>
    Private Shared Function ShowWindow(hWnd As IntPtr, cmd As Integer) As Boolean
    End Function

    <DllImport("user32.dll")>
    Private Shared Function IsIconic(hWnd As IntPtr) As Boolean
    End Function

    ''' <summary>
    ''' Brings the other program (LTFSCopyGUI.exe or LTFSCatalog.exe, in this program's folder) to the front if it is
    ''' running, otherwise starts it.
    ''' </summary>
    Public Shared Sub OpenCompanion(owner As IWin32Window, exeName As String)
        Dim folder As String = AppDomain.CurrentDomain.BaseDirectory
        Dim exe As String = System.IO.Path.Combine(folder, exeName)
        Dim name As String = System.IO.Path.GetFileNameWithoutExtension(exeName)
        For Each p As System.Diagnostics.Process In System.Diagnostics.Process.GetProcessesByName(name)
            Using p
                Try
                    Dim h As IntPtr = p.MainWindowHandle
                    If h <> IntPtr.Zero Then
                        If IsIconic(h) Then ShowWindow(h, 9) ' SW_RESTORE
                        SetForegroundWindow(h)
                        Return
                    End If
                Catch ex As InvalidOperationException
                    ' it has just exited
                End Try
            End Using
        Next
        If Not System.IO.File.Exists(exe) Then
            MessageBox.Show(owner, exeName & " is not in " & folder, name, MessageBoxButtons.OK, MessageBoxIcon.Information)
            Return
        End If
        Try
            System.Diagnostics.Process.Start(New System.Diagnostics.ProcessStartInfo(exe) With {.UseShellExecute = True, .WorkingDirectory = folder})
        Catch ex As System.ComponentModel.Win32Exception
            ' e.g. the elevation prompt was declined
        End Try
    End Sub

    ''' <summary>Help > Keyboard shortcuts: a list of keys and what they do, in the shared look.</summary>
    Public Shared Sub ShowShortcuts(owner As IWin32Window, title As String, rows As String(,))
        Using f As Form = BuildShortcutsForm(title, rows)
            f.ShowDialog(owner)
        End Using
    End Sub

    ''' <summary>The shortcut list window (separate from ShowShortcuts so it can be shown without a modal loop).</summary>
    Public Shared Function BuildShortcutsForm(title As String, rows As String(,)) As Form
        Dim f As New Form With {.Text = title, .FormBorderStyle = FormBorderStyle.FixedDialog, .MaximizeBox = False, .MinimizeBox = False,
                                .ShowInTaskbar = False, .StartPosition = FormStartPosition.CenterParent, .ClientSize = New Size(560, 380),
                                .Font = UiFont, .KeyPreview = True}
        Dim list As New ListView With {.View = View.Details, .FullRowSelect = True, .MultiSelect = False, .Dock = DockStyle.Fill,
                                       .HeaderStyle = ColumnHeaderStyle.Nonclickable}
        list.Columns.Add("Key")
        list.Columns.Add("Does")
        For i As Integer = 0 To rows.GetLength(0) - 1
            list.Items.Add(New ListViewItem(New String() {rows(i, 0), rows(i, 1)}))
        Next
        ' GrowAndShrink: a GrowOnly button measured at the screen DPI would keep the extra size the 96-dpi scaling adds
        Dim closeButton As New Button With {.Text = "Close", .DialogResult = DialogResult.OK, .AutoSize = True, .AutoSizeMode = AutoSizeMode.GrowAndShrink, .MinimumSize = New Size(84, 26)}
        Dim bottom As New FlowLayoutPanel With {.Dock = DockStyle.Bottom, .FlowDirection = FlowDirection.RightToLeft, .AutoSize = True, .AutoSizeMode = AutoSizeMode.GrowAndShrink,
                                                .Padding = New Padding(6)}
        bottom.Controls.Add(closeButton)
        f.Controls.Add(list)
        f.Controls.Add(bottom)
        f.AcceptButton = closeButton
        f.CancelButton = closeButton
        ' laid out in 96-dpi units and scaled once the controls exist, as LTFSCopyGUI's ApplyDynamicFormLayout
        f.AutoScaleDimensions = New SizeF(96.0F, 96.0F)
        GC.KeepAlive(f.AccessibilityObject)
        f.AutoScaleMode = AutoScaleMode.Dpi
        Apply(f, UiFont)
        AddHandler f.Shown, Sub()
                                list.AutoResizeColumn(0, ColumnHeaderAutoResizeStyle.ColumnContent)
                                list.Columns(0).Width += 16 * f.DeviceDpi \ 96
                                list.Columns(1).Width = Math.Max(list.ClientSize.Width - list.Columns(0).Width, 80)
                            End Sub
        Return f
    End Function

    ' ---- lists and trees: Explorer style (hover highlight, arrows instead of +/- boxes), double-buffered -----------

    <DllImport("uxtheme.dll", CharSet:=CharSet.Unicode)>
    Private Shared Function SetWindowTheme(hWnd As IntPtr, appName As String, idList As String) As Integer
    End Function

    <DllImport("user32.dll")>
    Private Shared Function SendMessage(hWnd As IntPtr, msg As Integer, wParam As IntPtr, lParam As IntPtr) As IntPtr
    End Function

    Private Const TVM_SETEXTENDEDSTYLE As Integer = &H1100 + 44
    Private Const TVS_EX_DOUBLEBUFFER As Integer = &H4

    Private Shared Sub StyleView(c As Control)
        Dim tree As TreeView = TryCast(c, TreeView)
        If tree IsNot Nothing AndAlso Not tree.IsHandleCreated AndAlso Not tree.CheckBoxes Then
            ' set before the window exists: changing these later re-creates it
            tree.ShowLines = False
            tree.FullRowSelect = True
        End If
        Dim list As ListView = TryCast(c, ListView)
        If list IsNot Nothing Then
            Try
                GetType(Control).GetProperty("DoubleBuffered", BindingFlags.Instance Or BindingFlags.NonPublic).SetValue(list, True, Nothing)
            Catch
            End Try
        End If
        RemoveHandler c.HandleCreated, AddressOf OnViewHandleCreated
        AddHandler c.HandleCreated, AddressOf OnViewHandleCreated
        If c.IsHandleCreated Then ThemeView(c)
    End Sub

    Private Shared Sub OnViewHandleCreated(sender As Object, e As EventArgs)
        Dim c As Control = TryCast(sender, Control)
        If c IsNot Nothing Then ThemeView(c)
    End Sub

    Private Shared Sub ThemeView(c As Control)
        Try
            SetWindowTheme(c.Handle, "Explorer", Nothing)
            If TypeOf c Is TreeView Then SendMessage(c.Handle, TVM_SETEXTENDEDSTYLE, New IntPtr(TVS_EX_DOUBLEBUFFER), New IntPtr(TVS_EX_DOUBLEBUFFER))
        Catch
            ' cosmetic only
        End Try
    End Sub

    ' ---- menus, tool bars, status bars ------------------------------------------------------------------------

    Private Shared Sub StyleStrip(ts As ToolStrip, baseFont As Font)
        If NeedsFont(ts.Font) Then ts.Font = baseFont
        StyleItems(ts.Items, baseFont)
    End Sub

    ''' <summary>A strip or item font that should follow the interface font: old face, or the system menu default.</summary>
    Private Shared Function NeedsFont(f As Font) As Boolean
        Return IsLegacyFace(f) OrElse IsMenuDefault(f)
    End Function

    ' A strip's own default font (internal ToolStripManager.DefaultFont) is the system menu font.
    Private Shared ReadOnly MenuDefault As Font = SystemFonts.MenuFont

    Private Shared Function IsMenuDefault(f As Font) As Boolean
        Return String.Equals(f.Name, MenuDefault.Name, StringComparison.OrdinalIgnoreCase) AndAlso Math.Abs(f.SizeInPoints - MenuDefault.SizeInPoints) < 0.1F
    End Function

    Private Shared Sub StyleItems(items As ToolStripItemCollection, baseFont As Font)
        For Each it As ToolStripItem In items
            If IsLegacyFace(it.Font) Then
                it.Font = Swap(it.Font, baseFont, False)
            ElseIf IsMenuDefault(it.Font) Then
                it.Font = baseFont
            End If
            Dim dd As ToolStripDropDownItem = TryCast(it, ToolStripDropDownItem)
            If dd IsNot Nothing AndAlso dd.HasDropDownItems Then
                If NeedsFont(dd.DropDown.Font) Then dd.DropDown.Font = baseFont
                StyleItems(dd.DropDownItems, baseFont)
            End If
        Next
    End Sub

    ''' <summary>Professional renderer with flat colours: white bars, hairlines, accent-tinted hover, no gradients.</summary>
    Private NotInheritable Class FlatRenderer
        Inherits ToolStripProfessionalRenderer

        Public Sub New()
            MyBase.New(New FlatColors())
            RoundedEdges = False
        End Sub

        Protected Overrides Sub OnRenderToolStripBorder(e As ToolStripRenderEventArgs)
            Dim ts As ToolStrip = e.ToolStrip
            If TypeOf ts Is ToolStripDropDown Then
                MyBase.OnRenderToolStripBorder(e)
            ElseIf TypeOf ts Is StatusStrip Then
                Using p As New Pen(FlatColors.Line)
                    e.Graphics.DrawLine(p, 0, 0, ts.Width, 0)
                End Using
            ElseIf Not TypeOf ts Is MenuStrip Then
                Using p As New Pen(FlatColors.Line)
                    e.Graphics.DrawLine(p, 0, ts.Height - 1, ts.Width, ts.Height - 1)
                End Using
            End If
        End Sub
    End Class

    Private NotInheritable Class FlatColors
        Inherits ProfessionalColorTable

        Public Shared ReadOnly Property Line As Color = Color.FromArgb(222, 222, 222)
        Private Shared ReadOnly Bar As Color = SystemColors.Window
        Private Shared ReadOnly Status As Color = SystemColors.Control
        Private Shared ReadOnly MenuEdge As Color = Color.FromArgb(204, 204, 204)
        ' the same tints as ModernCommandBar: accent at alpha 30 (hover) and 58 (pressed) over white
        Private Shared ReadOnly Hover As Color = Tint(30)
        Private Shared ReadOnly Press As Color = Tint(58)

        Private Shared Function Tint(alpha As Integer) As Color
            Dim a As Color = SystemColors.Highlight, b As Color = SystemColors.Window
            Return Color.FromArgb((a.R * alpha + b.R * (255 - alpha)) \ 255, (a.G * alpha + b.G * (255 - alpha)) \ 255, (a.B * alpha + b.B * (255 - alpha)) \ 255)
        End Function

        Public Sub New()
            UseSystemColors = False
        End Sub

        Public Overrides ReadOnly Property MenuStripGradientBegin As Color = Bar
        Public Overrides ReadOnly Property MenuStripGradientEnd As Color = Bar
        ' tool bars are light grey, so white search boxes and combo boxes on them stand out (the combo/text box colours are internal in .NET Framework)
        Public Overrides ReadOnly Property ToolStripGradientBegin As Color = Status
        Public Overrides ReadOnly Property ToolStripGradientMiddle As Color = Status
        Public Overrides ReadOnly Property ToolStripGradientEnd As Color = Status
        Public Overrides ReadOnly Property ToolStripBorder As Color = Line
        Public Overrides ReadOnly Property ToolStripContentPanelGradientBegin As Color = Bar
        Public Overrides ReadOnly Property ToolStripContentPanelGradientEnd As Color = Bar
        Public Overrides ReadOnly Property ToolStripPanelGradientBegin As Color = Bar
        Public Overrides ReadOnly Property ToolStripPanelGradientEnd As Color = Bar
        Public Overrides ReadOnly Property StatusStripGradientBegin As Color = Status
        Public Overrides ReadOnly Property StatusStripGradientEnd As Color = Status
        Public Overrides ReadOnly Property ToolStripDropDownBackground As Color = Bar
        Public Overrides ReadOnly Property ImageMarginGradientBegin As Color = Bar
        Public Overrides ReadOnly Property ImageMarginGradientMiddle As Color = Bar
        Public Overrides ReadOnly Property ImageMarginGradientEnd As Color = Bar
        Public Overrides ReadOnly Property MenuBorder As Color = MenuEdge
        Public Overrides ReadOnly Property MenuItemBorder As Color = Hover
        Public Overrides ReadOnly Property MenuItemSelected As Color = Hover
        Public Overrides ReadOnly Property MenuItemSelectedGradientBegin As Color = Hover
        Public Overrides ReadOnly Property MenuItemSelectedGradientEnd As Color = Hover
        Public Overrides ReadOnly Property MenuItemPressedGradientBegin As Color = Hover
        Public Overrides ReadOnly Property MenuItemPressedGradientMiddle As Color = Hover
        Public Overrides ReadOnly Property MenuItemPressedGradientEnd As Color = Hover
        Public Overrides ReadOnly Property ButtonSelectedHighlight As Color = Hover
        Public Overrides ReadOnly Property ButtonSelectedHighlightBorder As Color = Hover
        Public Overrides ReadOnly Property ButtonSelectedBorder As Color = Hover
        Public Overrides ReadOnly Property ButtonSelectedGradientBegin As Color = Hover
        Public Overrides ReadOnly Property ButtonSelectedGradientMiddle As Color = Hover
        Public Overrides ReadOnly Property ButtonSelectedGradientEnd As Color = Hover
        Public Overrides ReadOnly Property ButtonPressedHighlight As Color = Press
        Public Overrides ReadOnly Property ButtonPressedHighlightBorder As Color = Press
        Public Overrides ReadOnly Property ButtonPressedBorder As Color = Press
        Public Overrides ReadOnly Property ButtonPressedGradientBegin As Color = Press
        Public Overrides ReadOnly Property ButtonPressedGradientMiddle As Color = Press
        Public Overrides ReadOnly Property ButtonPressedGradientEnd As Color = Press
        Public Overrides ReadOnly Property ButtonCheckedHighlight As Color = Press
        Public Overrides ReadOnly Property ButtonCheckedHighlightBorder As Color = Press
        Public Overrides ReadOnly Property ButtonCheckedGradientBegin As Color = Press
        Public Overrides ReadOnly Property ButtonCheckedGradientMiddle As Color = Press
        Public Overrides ReadOnly Property ButtonCheckedGradientEnd As Color = Press
        Public Overrides ReadOnly Property CheckBackground As Color = Hover
        Public Overrides ReadOnly Property CheckSelectedBackground As Color = Press
        Public Overrides ReadOnly Property CheckPressedBackground As Color = Press
        Public Overrides ReadOnly Property SeparatorDark As Color = Line
        Public Overrides ReadOnly Property SeparatorLight As Color = Bar
        Public Overrides ReadOnly Property GripDark As Color = Line
        Public Overrides ReadOnly Property GripLight As Color = Bar
        Public Overrides ReadOnly Property OverflowButtonGradientBegin As Color = Bar
        Public Overrides ReadOnly Property OverflowButtonGradientMiddle As Color = Bar
        Public Overrides ReadOnly Property OverflowButtonGradientEnd As Color = Bar
        Public Overrides ReadOnly Property RaftingContainerGradientBegin As Color = Bar
        Public Overrides ReadOnly Property RaftingContainerGradientEnd As Color = Bar
    End Class
End Class
