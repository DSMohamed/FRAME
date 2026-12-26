// SPDX-License-Identifier: MPL-2.0
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Shape=System.Windows.Shapes.Path;
namespace Frame;

public class Icon : Viewbox
{
    static readonly Dictionary<string,string> Paths=new(){
        ["new"]="M12,5 V19 M5,12 H19",
        ["open"]="M3,19 V5 Q3,4 4,4 H9 L12,7 H19 V10 M3,19 L6,10 H22 L19,19 Z",
        ["save"]="M4,3 H17 L21,7 V21 H3 V3 Z M8,3 V10 H16 V3 M8,21 V14 H16 V21",
        ["export"]="M4,14 V20 H20 V14 M12,15 V3 M6.5,8.5 L12,3 L17.5,8.5",
        ["import"]="M4,14 V20 H20 V14 M12,3 V15 M6.5,9.5 L12,15 L17.5,9.5",
        ["undo"]="M9,5 L3,10 L9,15 M3,10 H14 C22,10 22,20 14,20 H12",
        ["redo"]="M15,5 L21,10 L15,15 M21,10 H10 C2,10 2,20 10,20 H12",
        ["media"]="M3,5 H21 V19 H3 Z M3,10 H21 M6,5 L9,10 M12,5 L15,10 M17,5 L20,10",
        ["monitor"]="M3,4 H21 V17 H3 Z M12,17 V21 M8,21 H16",
        ["sliders"]="M3,7 H7 M12,7 H21 M3,17 H13 M18,17 H21 M7,5 H12 V9 H7 Z M13,15 H18 V19 H13 Z",
        ["play"]="M6,3 L21,12 L6,21 Z",
        ["pause"]="M6,4 H9 V20 H6 Z M15,4 H18 V20 H15 Z",
        ["next"]="M6,6 L15,12 L6,18 Z M18,5 V19",
        ["prev"]="M18,6 L9,12 L18,18 Z M6,5 V19",
        ["start"]="M11,5 L4,12 L11,19 M20,5 L13,12 L20,19",
        ["end"]="M4,5 L11,12 L4,19 M13,5 L20,12 L13,19",
        ["audio"]="M3,9 H7 L12,5 V19 L7,15 H3 Z M15,8 Q19,12 15,16 M18,4 Q26,12 18,20",
        ["mute"]="M3,9 H7 L12,5 V19 L7,15 H3 Z M16,9 L22,15 M16,15 L22,9",
        ["cut"]="M8,9 L20,20 M8,15 L20,4 M9,6.5 A3.2,3.2 0 1 1 2.6,6.5 A3.2,3.2 0 1 1 9,6.5 M9,17.5 A3.2,3.2 0 1 1 2.6,17.5 A3.2,3.2 0 1 1 9,17.5",
        ["trash"]="M3,6 H21 M9,6 V3 H15 V6 M6,6 L7,21 H17 L18,6 M10,10 V17 M14,10 V17",
        ["clone"]="M4,15 H3 V3 H15 V5 M8,9 H20 V21 H8 Z",
        ["text"]="M4,7 V4 H20 V7 M12,4 V20 M8,20 H16",
        ["snap"]="M4,4 H9 V13 A3,3 0 0 0 15,13 V4 H20 V13 A8,8 0 0 1 4,13 Z M4,9 H9 M15,9 H20",
        ["fit"]="M3,9 V4 H8 M16,4 H21 V9 M21,15 V20 H16 M8,20 H3 V15 M7,12 H17",
        ["minus"]="M5,12 H19",
        ["close"]="M6,6 L18,18 M6,18 L18,6",
        ["max"]="M5,5 H19 V19 H5 Z",
        ["folder"]="M2,6 H9 L11,8 H22 V20 H2 Z",
        ["timeline"]="M3,4 H15 V8 H3 Z M9,11 H21 V15 H9 Z M3,18 H13 V21 H3 Z",
        ["help"]="M21,12 A9,9 0 1 1 3,12 A9,9 0 1 1 21,12 M9,9 C9,5 16,5 15,9 C15,11 12,11 12,14 M12,17 V17.3",
        ["reload"]="M4,10 A8,8 0 1 1 5,17 M4,4 V10 H10",
        ["expand"]="M3,9 V3 H9 M15,3 H21 V9 M21,15 V21 H15 M9,21 H3 V15"
    };
    string kind="";
    public Icon(){Width=17;Height=17;Focusable=false;}
    public string Kind
    {
        get=>kind;
        set
        {
            kind=value;
            var box=new Canvas{Width=24,Height=24};
            var shape=new Shape{Data=Geometry.Parse(Paths[value]),StrokeThickness=1.8,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};
            shape.SetBinding(Shape.StrokeProperty,new System.Windows.Data.Binding("(TextElement.Foreground)"){Source=this});
            if(value is "play" or "pause" or "next" or "prev")shape.SetBinding(Shape.FillProperty,new System.Windows.Data.Binding("(TextElement.Foreground)"){Source=this});
            box.Children.Add(shape); Child=box;
        }
    }
}
