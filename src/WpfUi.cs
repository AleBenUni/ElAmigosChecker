using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace ElAmigosChecker
{
    public static class WpfUi
    {
        public const string SharedStyles = @"
        <Style TargetType=""Button"">
            <Setter Property=""Background"" Value=""#2A2B3D""/>
            <Setter Property=""Foreground"" Value=""#CDD6F4""/>
            <Setter Property=""BorderBrush"" Value=""#3E4059""/>
            <Setter Property=""BorderThickness"" Value=""1""/>
            <Setter Property=""Padding"" Value=""11,6""/>
            <Setter Property=""Margin"" Value=""0,0,7,0""/>
            <Setter Property=""Cursor"" Value=""Hand""/>
            <Setter Property=""FontFamily"" Value=""Segoe UI""/>
            <Setter Property=""FontSize"" Value=""12.5""/>
            <Setter Property=""FontWeight"" Value=""SemiBold""/>
            <Setter Property=""Template"">
                <Setter.Value>
                    <ControlTemplate TargetType=""Button"">
                        <Border x:Name=""bd"" Background=""{TemplateBinding Background}""
                                BorderBrush=""{TemplateBinding BorderBrush}""
                                BorderThickness=""{TemplateBinding BorderThickness}""
                                CornerRadius=""6"" Padding=""{TemplateBinding Padding}"">
                            <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
                        </Border>
                        <ControlTemplate.Triggers>
                            <Trigger Property=""IsMouseOver"" Value=""True"">
                                <Setter TargetName=""bd"" Property=""Opacity"" Value=""0.88""/>
                                <Setter TargetName=""bd"" Property=""BorderBrush"" Value=""#7F849C""/>
                            </Trigger>
                            <Trigger Property=""IsPressed"" Value=""True"">
                                <Setter TargetName=""bd"" Property=""Opacity"" Value=""0.72""/>
                            </Trigger>
                            <Trigger Property=""IsEnabled"" Value=""False"">
                                <Setter TargetName=""bd"" Property=""Opacity"" Value=""0.34""/>
                            </Trigger>
                        </ControlTemplate.Triggers>
                    </ControlTemplate>
                </Setter.Value>
            </Setter>
        </Style>
        <Style TargetType=""TextBox"">
            <Setter Property=""Background"" Value=""#252637""/>
            <Setter Property=""Foreground"" Value=""#CDD6F4""/>
            <Setter Property=""CaretBrush"" Value=""#CBA6F7""/>
            <Setter Property=""BorderBrush"" Value=""#3E4059""/>
            <Setter Property=""BorderThickness"" Value=""1""/>
            <Setter Property=""Padding"" Value=""8,5""/>
            <Setter Property=""FontFamily"" Value=""Segoe UI""/>
            <Setter Property=""FontSize"" Value=""13""/>
            <Setter Property=""Template"">
                <Setter.Value>
                    <ControlTemplate TargetType=""TextBox"">
                        <Border x:Name=""bd"" Background=""{TemplateBinding Background}""
                                BorderBrush=""{TemplateBinding BorderBrush}""
                                BorderThickness=""{TemplateBinding BorderThickness}""
                                CornerRadius=""6"">
                            <ScrollViewer x:Name=""PART_ContentHost"" Margin=""2,0""/>
                        </Border>
                        <ControlTemplate.Triggers>
                            <Trigger Property=""IsKeyboardFocusWithin"" Value=""True"">
                                <Setter TargetName=""bd"" Property=""BorderBrush"" Value=""#CBA6F7""/>
                            </Trigger>
                        </ControlTemplate.Triggers>
                    </ControlTemplate>
                </Setter.Value>
            </Setter>
        </Style>
        <Style TargetType=""ScrollBar"">
            <Setter Property=""Background"" Value=""Transparent""/>
            <Setter Property=""Width"" Value=""8""/>
            <Setter Property=""MinWidth"" Value=""8""/>
            <Setter Property=""Template"">
                <Setter.Value>
                    <ControlTemplate TargetType=""ScrollBar"">
                        <Grid Background=""#161622"">
                            <Track Name=""PART_Track"" IsDirectionReversed=""True"">
                                <Track.DecreaseRepeatButton>
                                    <RepeatButton Command=""ScrollBar.PageUpCommand"" Opacity=""0"" IsTabStop=""False""/>
                                </Track.DecreaseRepeatButton>
                                <Track.IncreaseRepeatButton>
                                    <RepeatButton Command=""ScrollBar.PageDownCommand"" Opacity=""0"" IsTabStop=""False""/>
                                </Track.IncreaseRepeatButton>
                                <Track.Thumb>
                                    <Thumb>
                                        <Thumb.Template>
                                            <ControlTemplate TargetType=""Thumb"">
                                                <Border x:Name=""th"" Background=""#3B3D57"" CornerRadius=""4"" Margin=""1,2,1,2""/>
                                                <ControlTemplate.Triggers>
                                                    <Trigger Property=""IsMouseOver"" Value=""True"">
                                                        <Setter TargetName=""th"" Property=""Background"" Value=""#585B70""/>
                                                    </Trigger>
                                                    <Trigger Property=""IsDragging"" Value=""True"">
                                                        <Setter TargetName=""th"" Property=""Background"" Value=""#CBA6F7""/>
                                                    </Trigger>
                                                </ControlTemplate.Triggers>
                                            </ControlTemplate>
                                        </Thumb.Template>
                                    </Thumb>
                                </Track.Thumb>
                            </Track>
                        </Grid>
                        <ControlTemplate.Triggers>
                            <Trigger Property=""Orientation"" Value=""Horizontal"">
                                <Setter Property=""Width"" Value=""Auto""/>
                                <Setter Property=""MinWidth"" Value=""0""/>
                                <Setter Property=""Height"" Value=""8""/>
                                <Setter Property=""MinHeight"" Value=""8""/>
                                <Setter TargetName=""PART_Track"" Property=""IsDirectionReversed"" Value=""False""/>
                            </Trigger>
                        </ControlTemplate.Triggers>
                    </ControlTemplate>
                </Setter.Value>
            </Setter>
        </Style>";

        public static string MainWindowXaml()
        {
            return @"
<Window xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
        xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml""
        Title=""ElAmigosChecker"" Height=""750"" Width=""1280"" MinHeight=""520"" MinWidth=""760""
        WindowStartupLocation=""CenterScreen"" Background=""#161622"" Foreground=""#CDD6F4""
        FontFamily=""Segoe UI"" UseLayoutRounding=""True"" SnapsToDevicePixels=""True"">
    <WindowChrome.WindowChrome>
        <WindowChrome CaptionHeight=""34"" ResizeBorderThickness=""6"" GlassFrameThickness=""0,0,0,1"" CornerRadius=""8"" UseAeroCaptionButtons=""False""/>
    </WindowChrome.WindowChrome>
    <Window.Resources>" + SharedStyles + @"
        <Style x:Key=""WinCtrlBtn"" TargetType=""Button"">
            <Setter Property=""Background"" Value=""Transparent""/>
            <Setter Property=""Foreground"" Value=""#A6ADC8""/>
            <Setter Property=""BorderThickness"" Value=""0""/>
            <Setter Property=""Width"" Value=""44""/>
            <Setter Property=""Height"" Value=""34""/>
            <Setter Property=""FontSize"" Value=""12""/>
            <Setter Property=""WindowChrome.IsHitTestVisibleInChrome"" Value=""True""/>
            <Setter Property=""Template"">
                <Setter.Value>
                    <ControlTemplate TargetType=""Button"">
                        <Border x:Name=""bd"" Background=""{TemplateBinding Background}"">
                            <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
                        </Border>
                        <ControlTemplate.Triggers>
                            <Trigger Property=""IsMouseOver"" Value=""True"">
                                <Setter TargetName=""bd"" Property=""Background"" Value=""#2A2B3D""/>
                                <Setter Property=""Foreground"" Value=""#F5F5FA""/>
                            </Trigger>
                            <Trigger Property=""IsPressed"" Value=""True"">
                                <Setter TargetName=""bd"" Property=""Background"" Value=""#383A52""/>
                            </Trigger>
                        </ControlTemplate.Triggers>
                    </ControlTemplate>
                </Setter.Value>
            </Setter>
        </Style>
        <Style x:Key=""WinCloseBtn"" TargetType=""Button"" BasedOn=""{StaticResource WinCtrlBtn}"">
            <Setter Property=""Template"">
                <Setter.Value>
                    <ControlTemplate TargetType=""Button"">
                        <Border x:Name=""bd"" Background=""{TemplateBinding Background}"">
                            <ContentPresenter HorizontalAlignment=""Center"" VerticalAlignment=""Center""/>
                        </Border>
                        <ControlTemplate.Triggers>
                            <Trigger Property=""IsMouseOver"" Value=""True"">
                                <Setter TargetName=""bd"" Property=""Background"" Value=""#E64553""/>
                                <Setter Property=""Foreground"" Value=""#FFFFFF""/>
                            </Trigger>
                            <Trigger Property=""IsPressed"" Value=""True"">
                                <Setter TargetName=""bd"" Property=""Background"" Value=""#B8323F""/>
                            </Trigger>
                        </ControlTemplate.Triggers>
                    </ControlTemplate>
                </Setter.Value>
            </Setter>
        </Style>
        <Style TargetType=""ContextMenu"">
            <Setter Property=""Background"" Value=""#252637""/>
            <Setter Property=""Foreground"" Value=""#CDD6F4""/>
            <Setter Property=""BorderBrush"" Value=""#45475A""/>
            <Setter Property=""BorderThickness"" Value=""1""/>
            <Setter Property=""Padding"" Value=""4""/>
        </Style>
        <Style TargetType=""MenuItem"">
            <Setter Property=""Background"" Value=""Transparent""/>
            <Setter Property=""Foreground"" Value=""#CDD6F4""/>
            <Setter Property=""Padding"" Value=""8,5""/>
            <Setter Property=""FontSize"" Value=""12.5""/>
        </Style>
    </Window.Resources>

    <Border Name=""bdRoot"" BorderBrush=""#2A2B3D"" BorderThickness=""1"">
    <Grid>
        <Grid.RowDefinitions>
            <RowDefinition Height=""34""/>
            <RowDefinition Height=""*""/>
        </Grid.RowDefinitions>

        <!-- Custom Dark Title Bar -->
        <DockPanel Grid.Row=""0"" Background=""#12121C"" LastChildFill=""False"">
            <StackPanel DockPanel.Dock=""Left"" Orientation=""Horizontal"" VerticalAlignment=""Center"" Margin=""12,0,0,0"">
                <Image Name=""imgTitleIcon"" Width=""16"" Height=""16"" Margin=""0,0,8,0"" RenderOptions.BitmapScalingMode=""HighQuality""/>
                <TextBlock Name=""txtTitleBar"" Text=""ElAmigosChecker"" FontSize=""12"" FontWeight=""SemiBold"" Foreground=""#BAC2DE"" VerticalAlignment=""Center""/>
            </StackPanel>
            <StackPanel DockPanel.Dock=""Right"" Orientation=""Horizontal"">
                <Button Name=""btnWinMin"" Style=""{StaticResource WinCtrlBtn}"" Content=""&#x2500;"" ToolTip=""Minimize""/>
                <Button Name=""btnWinMax"" Style=""{StaticResource WinCtrlBtn}"" Content=""&#x25A1;"" ToolTip=""Maximize""/>
                <Button Name=""btnWinClose"" Style=""{StaticResource WinCloseBtn}"" Content=""&#x2715;"" ToolTip=""Close""/>
            </StackPanel>
        </DockPanel>

    <Grid Grid.Row=""1"" Margin=""20,14,20,16"">
        <Grid.RowDefinitions>
            <RowDefinition Height=""Auto""/>
            <RowDefinition Height=""Auto""/>
            <RowDefinition Height=""Auto""/>
            <RowDefinition Height=""*""/>
            <RowDefinition Height=""Auto""/>
            <RowDefinition Height=""Auto""/>
        </Grid.RowDefinitions>

        <Grid Grid.Row=""0"" Margin=""0,0,0,10"">
            <Grid.RowDefinitions>
                <RowDefinition Height=""Auto""/>
                <RowDefinition Height=""Auto""/>
            </Grid.RowDefinitions>
            <Grid.ColumnDefinitions>
                <ColumnDefinition Width=""Auto""/>
                <ColumnDefinition Width=""*""/>
            </Grid.ColumnDefinitions>
            <StackPanel Grid.Row=""0"" Grid.Column=""0"" Orientation=""Horizontal"" VerticalAlignment=""Center"" Margin=""0,0,12,0"">
                <TextBlock Text=""ElAmigos Checker"" FontSize=""21"" FontWeight=""Bold"" Foreground=""#F5F5FA""/>
                <Border Background=""#2A243D"" CornerRadius=""5"" Padding=""7,2"" Margin=""10,2,0,0"" VerticalAlignment=""Center"">
                    <TextBlock Name=""txtPcBadge"" Text=""PC"" FontSize=""11.5"" FontWeight=""Bold"" Foreground=""#CBA6F7""/>
                </Border>
            </StackPanel>
            <WrapPanel Grid.Row=""0"" Grid.Column=""1"" Orientation=""Horizontal"" HorizontalAlignment=""Right"" VerticalAlignment=""Center"">
                <Button Name=""btnAppUpdate"" Content=""Update"" Margin=""0,2,7,2"" Visibility=""Collapsed"" Background=""#1E3528"" Foreground=""#A6E3A1"" BorderBrush=""#A6E3A1""/>
                <Button Name=""btnPaths"" Content=""Paths"" Margin=""0,2,7,2"" Background=""#2A243D"" Foreground=""#CBA6F7"" BorderBrush=""#493B6B""/>
                <Button Name=""btnAddApp"" Content=""+ Add"" Margin=""0,2,7,2"" Background=""#A6E3A1"" Foreground=""#11111B"" BorderBrush=""#A6E3A1""/>
                <Button Name=""btnHidden"" Content=""Hidden"" Margin=""0,2,7,2""/>
                <Button Name=""btnUpdateAllReg"" Content=""Sync Registry"" Margin=""0,2,7,2"" IsEnabled=""False"" Background=""#FAB387"" Foreground=""#11111B"" BorderBrush=""#FAB387""/>
                <Button Name=""btnRefresh"" Content=""Refresh (F5)"" Margin=""0,2,7,2"" Background=""#89B4FA"" Foreground=""#11111B"" BorderBrush=""#89B4FA""/>
                <Button Name=""btnExport"" Content=""CSV"" Margin=""0,2,7,2""/>
                <Button Name=""btnLang"" Content=""IT / EN"" Margin=""0,2,0,2"" Background=""#252637"" BorderBrush=""#3E4059""/>
            </WrapPanel>
            <TextBlock Name=""txtSummary"" Grid.Row=""1"" Grid.ColumnSpan=""2"" Text=""..."" FontSize=""12.5"" Foreground=""#9399B2"" Margin=""0,4,0,0"" TextWrapping=""Wrap""/>
        </Grid>

        <ProgressBar Name=""pbLoading"" Grid.Row=""1"" Height=""4"" IsIndeterminate=""True"" Visibility=""Collapsed""
                     Margin=""0,0,0,12"" Background=""#252637"" Foreground=""#CBA6F7"" BorderThickness=""0""/>

        <Grid Grid.Row=""2"" Margin=""0,0,0,12"">
            <Grid.ColumnDefinitions>
                <ColumnDefinition Width=""*""/>
                <ColumnDefinition Width=""Auto""/>
            </Grid.ColumnDefinitions>
            <WrapPanel Grid.Column=""0"" Orientation=""Horizontal"" VerticalAlignment=""Center"" Margin=""0,0,12,0"">
                <Button Name=""pillAll"" Content=""All (0)"" Background=""#313244"" BorderBrush=""#CBA6F7"" Padding=""11,5""/>
                <Button Name=""pillDownload"" Content=""Download (0)"" Background=""#291D26"" Foreground=""#F38BA8"" BorderBrush=""#3B2533"" Padding=""11,5""/>
                <Button Name=""pillReadyI"" Content=""Ready (0)"" Background=""#29251C"" Foreground=""#F9E2AF"" BorderBrush=""#3D3624"" Padding=""11,5""/>
                <Button Name=""pillVerify"" Content=""Verify (0)"" Background=""#1D2833"" Foreground=""#89DCEB"" BorderBrush=""#283A4A"" Padding=""11,5""/>
                <Button Name=""pillOk"" Content=""Up to date (0)"" Background=""#1C2922"" Foreground=""#A6E3A1"" BorderBrush=""#263B2F"" Padding=""11,5""/>
            </WrapPanel>
            <StackPanel Grid.Column=""1"" Orientation=""Horizontal"" HorizontalAlignment=""Right"" VerticalAlignment=""Center"">
                <TextBox Name=""txtSearch"" Width=""220""/>
                <Button Name=""btnClearSearch"" Content=""X"" Width=""28"" Padding=""0"" Margin=""4,0,0,0"" Visibility=""Collapsed""/>
            </StackPanel>
        </Grid>

        <Border Grid.Row=""3"" Background=""#1C1C2B"" BorderBrush=""#2E3047"" BorderThickness=""1"" CornerRadius=""8"" Padding=""1"">
            <DataGrid Name=""dgGames"" AutoGenerateColumns=""False"" IsReadOnly=""True""
                      SelectionMode=""Single"" CanUserAddRows=""False"" GridLinesVisibility=""Horizontal""
                      Background=""Transparent"" RowBackground=""#1C1C2B"" AlternatingRowBackground=""#202031""
                      Foreground=""#CDD6F4"" BorderThickness=""0"" HeadersVisibility=""Column""
                      HorizontalGridLinesBrush=""#292A3D"" FontSize=""13"" RowHeight=""36""
                      EnableRowVirtualization=""True"" VirtualizingPanel.IsVirtualizing=""True"" VirtualizingPanel.VirtualizationMode=""Recycling""
                      CanUserResizeRows=""False"" FocusVisualStyle=""{x:Null}"">
                <DataGrid.Resources>
                    <SolidColorBrush x:Key=""{x:Static SystemColors.HighlightBrushKey}"" Color=""#32344D""/>
                    <SolidColorBrush x:Key=""{x:Static SystemColors.InactiveSelectionHighlightBrushKey}"" Color=""#2A2B40""/>
                    <SolidColorBrush x:Key=""{x:Static SystemColors.HighlightTextBrushKey}"" Color=""#FFFFFF""/>
                    <SolidColorBrush x:Key=""{x:Static SystemColors.InactiveSelectionHighlightTextBrushKey}"" Color=""#CDD6F4""/>
                </DataGrid.Resources>
                <DataGrid.ContextMenu>
                    <ContextMenu Name=""cmRow"">
                        <MenuItem Name=""miDetails"" Header=""Details""/>
                        <MenuItem Name=""miOpenSite"" Header=""Web page""/>
                        <Separator Background=""#3E4059""/>
                        <MenuItem Name=""miOpenG"" Header=""Open install folder""/>
                        <MenuItem Name=""miOpenI"" Header=""Open installer folder""/>
                        <Separator Background=""#3E4059""/>
                        <MenuItem Name=""miMatch"" Header=""Match site...""/>
                        <MenuItem Name=""miSetVerG"" Header=""Set local version...""/>
                        <MenuItem Name=""miUpdateReg"" Header=""Sync Registry""/>
                        <Separator Background=""#3E4059""/>
                        <MenuItem Name=""miRemove"" Header=""Hide"" Foreground=""#F38BA8""/>
                    </ContextMenu>
                </DataGrid.ContextMenu>
                <DataGrid.ColumnHeaderStyle>
                    <Style TargetType=""DataGridColumnHeader"">
                        <Setter Property=""Background"" Value=""#252638""/>
                        <Setter Property=""Foreground"" Value=""#A6ADC8""/>
                        <Setter Property=""Padding"" Value=""12,9""/>
                        <Setter Property=""FontSize"" Value=""12""/>
                        <Setter Property=""FontWeight"" Value=""SemiBold""/>
                        <Setter Property=""BorderBrush"" Value=""#2E3047""/>
                        <Setter Property=""BorderThickness"" Value=""0,0,1,1""/>
                    </Style>
                </DataGrid.ColumnHeaderStyle>
                <DataGrid.CellStyle>
                    <Style TargetType=""DataGridCell"">
                        <Setter Property=""BorderThickness"" Value=""0""/>
                        <Setter Property=""FocusVisualStyle"" Value=""{x:Null}""/>
                        <Setter Property=""Template"">
                            <Setter.Value>
                                <ControlTemplate TargetType=""DataGridCell"">
                                    <Border Background=""{TemplateBinding Background}"" Padding=""12,0"">
                                        <ContentPresenter VerticalAlignment=""Center""/>
                                    </Border>
                                </ControlTemplate>
                            </Setter.Value>
                        </Setter>
                    </Style>
                </DataGrid.CellStyle>
                <DataGrid.Columns>
                    <DataGridTemplateColumn Header=""Game"" Width=""2.2*"" SortMemberPath=""BaseName"">
                        <DataGridTemplateColumn.CellTemplate>
                            <DataTemplate>
                                <TextBlock Text=""{Binding Gioco}"" Foreground=""#F2F4FF"" FontWeight=""SemiBold"" TextTrimming=""CharacterEllipsis""/>
                            </DataTemplate>
                        </DataGridTemplateColumn.CellTemplate>
                    </DataGridTemplateColumn>
                    <DataGridTemplateColumn Header=""Installed"" Width=""125"" SortMemberPath=""InstallataG"">
                        <DataGridTemplateColumn.CellTemplate>
                            <DataTemplate>
                                <TextBlock Text=""{Binding InstallataG}"" FontFamily=""Consolas"" FontSize=""12.5"" Foreground=""#CDD6F4""/>
                            </DataTemplate>
                        </DataGridTemplateColumn.CellTemplate>
                    </DataGridTemplateColumn>
                    <DataGridTemplateColumn Header=""Registry"" Width=""115"" SortMemberPath=""Registro"">
                        <DataGridTemplateColumn.CellTemplate>
                            <DataTemplate>
                                <TextBlock Text=""{Binding Registro}"" FontFamily=""Consolas"" FontSize=""12.5"" Foreground=""{Binding RegFg}""/>
                            </DataTemplate>
                        </DataGridTemplateColumn.CellTemplate>
                    </DataGridTemplateColumn>
                    <DataGridTemplateColumn Header=""Installer"" Width=""125"" SortMemberPath=""InstallerI"">
                        <DataGridTemplateColumn.CellTemplate>
                            <DataTemplate>
                                <TextBlock Text=""{Binding InstallerI}"" FontFamily=""Consolas"" FontSize=""12.5"" Foreground=""#BAC2DE""/>
                            </DataTemplate>
                        </DataGridTemplateColumn.CellTemplate>
                    </DataGridTemplateColumn>
                    <DataGridTemplateColumn Header=""Online (ElAmigos)"" Width=""195"" SortMemberPath=""Online"">
                        <DataGridTemplateColumn.CellTemplate>
                            <DataTemplate>
                                <StackPanel Orientation=""Horizontal"" VerticalAlignment=""Center"" ToolTip=""{Binding OnlineTooltip}"">
                                    <TextBlock Text=""{Binding Online}"" FontFamily=""Consolas"" FontSize=""12.5"" Foreground=""{Binding OnlineFg}"" FontWeight=""SemiBold""/>
                                    <Border Background=""#38301E"" BorderBrush=""#F9E2AF"" BorderThickness=""1"" CornerRadius=""4"" Padding=""5,1"" Margin=""6,0,0,0"" Visibility=""{Binding NewBadgeVis}"">
                                        <TextBlock Text=""{Binding NewBadgeText}"" Foreground=""#F9E2AF"" FontSize=""10"" FontWeight=""Bold""/>
                                    </Border>
                                </StackPanel>
                            </DataTemplate>
                        </DataGridTemplateColumn.CellTemplate>
                    </DataGridTemplateColumn>
                    <DataGridTemplateColumn Header=""Status"" Width=""230"" SortMemberPath=""Priority"">
                        <DataGridTemplateColumn.CellTemplate>
                            <DataTemplate>
                                <Border Background=""{Binding BadgeBg}"" CornerRadius=""10"" Padding=""10,3"" HorizontalAlignment=""Left"">
                                    <TextBlock Text=""{Binding Stato}"" Foreground=""{Binding BadgeFg}"" FontSize=""11.5"" FontWeight=""SemiBold""/>
                                </Border>
                            </DataTemplate>
                        </DataGridTemplateColumn.CellTemplate>
                    </DataGridTemplateColumn>
                </DataGrid.Columns>
            </DataGrid>
        </Border>

        <!-- Expandable Inline Multi-Copy Drawer (only visible when selected game has 2+ copies on this PC!) -->
        <Border Name=""bdCopies"" Grid.Row=""4"" Visibility=""Collapsed"" Background=""#1F1F30"" BorderBrush=""#CBA6F7"" BorderThickness=""1"" CornerRadius=""8"" Padding=""12,8"" Margin=""0,10,0,0"">
            <StackPanel>
                <TextBlock Name=""lblCopiesHeader"" Text=""Copies:"" FontSize=""12"" FontWeight=""Bold"" Foreground=""#CBA6F7"" Margin=""0,0,0,6""/>
                <ScrollViewer MaxHeight=""130"" VerticalScrollBarVisibility=""Auto"" HorizontalScrollBarVisibility=""Disabled"">
                    <StackPanel Name=""spCopiesList""/>
                </ScrollViewer>
            </StackPanel>
        </Border>

        <Border Grid.Row=""5"" Background=""#1C1C2B"" BorderBrush=""#2E3047"" BorderThickness=""1"" CornerRadius=""8"" Padding=""10,8"" Margin=""0,12,0,0"">
            <Grid>
                <Grid.RowDefinitions>
                    <RowDefinition Height=""Auto""/>
                    <RowDefinition Height=""Auto""/>
                </Grid.RowDefinitions>
                <Grid.ColumnDefinitions>
                    <ColumnDefinition Width=""*""/>
                    <ColumnDefinition Width=""Auto""/>
                </Grid.ColumnDefinitions>
                <WrapPanel Grid.Row=""0"" Grid.Column=""0"" Orientation=""Horizontal"" VerticalAlignment=""Center"">
                    <Button Name=""btnDetails"" Content=""Details"" IsEnabled=""False"" Background=""#CBA6F7"" Foreground=""#11111B"" BorderBrush=""#CBA6F7""/>
                    <Button Name=""btnOpenSite"" Content=""Web page"" IsEnabled=""False""/>
                    <Button Name=""btnOpenG"" Content=""Open install"" IsEnabled=""False""/>
                    <Button Name=""btnOpenI"" Content=""Open installer"" IsEnabled=""False""/>
                    <Border Width=""1"" Background=""#3E4059"" Margin=""6,3,12,3""/>
                    <Button Name=""btnMatchSite"" Content=""Match site"" IsEnabled=""False"" Background=""#253638"" Foreground=""#94E2D5"" BorderBrush=""#355254""/>
                    <Button Name=""btnSetVerG"" Content=""Set version"" IsEnabled=""False""/>
                    <Button Name=""btnUpdateReg"" Content=""Update Reg."" IsEnabled=""False"" Background=""#3B2D23"" Foreground=""#FAB387"" BorderBrush=""#594130""/>
                </WrapPanel>
                <Button Name=""btnRemoveApp"" Grid.Row=""0"" Grid.Column=""1"" Content=""Hide"" IsEnabled=""False"" Background=""#38202A"" Foreground=""#F38BA8"" BorderBrush=""#542D3D"" Margin=""8,0,0,0"" VerticalAlignment=""Center""/>
                <TextBlock Name=""txtSelectedInfo"" Grid.Row=""1"" Grid.ColumnSpan=""2"" Text="""" VerticalAlignment=""Center""
                           Foreground=""#7F849C"" FontSize=""11.5"" Margin=""2,6,2,0"" TextTrimming=""CharacterEllipsis""
                           ToolTip=""{Binding Text, RelativeSource={RelativeSource Self}}""/>
            </Grid>
        </Border>
    </Grid>
    </Grid>
    </Border>
</Window>";
        }
    }
}
