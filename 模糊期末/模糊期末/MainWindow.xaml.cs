using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace 模糊期末
{
    public partial class MainWindow : Window
    {
        
        // x y 初始化 phiF: 0=右, 90=下, 180=左, 270=上（順時針）
        double xF = 0;
        double yF = 0;
        double phiF = 90;

        // 顯示轉換
        const double Scale = 2.0;     // fuzzy -> px
        const double yBasePx = 275;   // yF=0 對應畫布上的基準線

        // UI ↔ Fuzzy（UI: 0 往下）
        // ui=0(下) -> phiF=90(下)  => phiF = ui + 90
        const double UI_TO_FUZZY_OFFSET = 90;
        const double FUZZY_TO_UI_OFFSET = -90;
        //const double UI_TO_FUZZY_OFFSET = 0;
        //const double FUZZY_TO_UI_OFFSET = -0;

        // 圖片校正：RotateTransform=135 是正下
        //const double IMAGE_OFFSET_DEG = 45;
        const double IMAGE_OFFSET_DEG = 135;

        //  Timer 
        DispatcherTimer simTimer;
        bool isRunning = false;

        //  軌跡 
        const int MaxTrailDots = 3000;
        readonly List<Ellipse> trailDots = new();

        //  終止條件 
        const double TargetXF = 50.0;
        const double XTol = 1.5;
        const double TargetPhiF = 90.0;  // fuzzy phiF 接近 90 (朝下)
        const double PhiTol = 0.1;

        public MainWindow()
        {
            InitializeComponent();

            simTimer = new DispatcherTimer();
            simTimer.Interval = TimeSpan.FromMilliseconds(300);
            simTimer.Tick += SimTimer_Tick;

            // 參考虛線
            var dashedLine = new Line
            {
                X1 = 100,
                Y1 = 0,
                X2 = 100,
                Y2 = 300,
                Stroke = Brushes.Gray,
                StrokeThickness = 2,
                StrokeDashArray = new DoubleCollection { 5, 5 }
            };
            fuzzy_print_Canvas.Children.Add(dashedLine);

            // 載入箭頭圖
            ArrowImg.Source = new BitmapImage(new Uri(
                "C:\\Users\\jerry\\source\\repos\\模糊期末\\模糊期末\\images_car.png",
                UriKind.Absolute));

            Redraw();
        }

        //  初始化 button
        private void Set_button_Click(object sender, RoutedEventArgs e)
        {
            if (!double.TryParse(X_number.Text, out double xInput))
            {
                Fuzzy_print_textBox.Text = "X 輸入錯誤";
                return;
            }
            if (!double.TryParse(Angle_number.Text, out double uiAngle))
            {
                Fuzzy_print_textBox.Text = "角度輸入錯誤";
                return;
            }

            StopSim();
            ClearTrail();
            Fuzzy_print_textBox.Clear();

            xF = Clamp(xInput, 0, 100);
            yF = 0;

            phiF = WrapPhiToRange(UiToFuzzyPhi(uiAngle));  // ★必做：wrap 到 [-90,270)

            Redraw();
            AddTrailDot(CurrentXPx(), CurrentYPx());

            Fuzzy_print_textBox.AppendText(
                $"Init: xF={xF:F2}, yF={yF:F2}, uiPhi={uiAngle:F2}, phiF={phiF:F2}\n");
        }

        //  Run / Stop button
        private void Run_button_Click(object sender, RoutedEventArgs e)
        {
            if (!double.TryParse(X_number.Text, out double xInput))
            {
                Fuzzy_print_textBox.Text = "X 輸入錯誤";
                return;
            }
            else if (!double.TryParse(Angle_number.Text, out double uiAngle))
            {
                Fuzzy_print_textBox.Text = "角度輸入錯誤";
                return;
            }else
            {
                if (!isRunning) StartSim();
                else StopSim();
            }
            
        }

        void StartSim()
        {
            simTimer.Start();
            isRunning = true;
            Run_button.Content = "停止";
        }

        void StopSim()
        {
            simTimer.Stop();
            isRunning = false;
            Run_button.Content = "執行";
        }

        //  Timer 
        private void SimTimer_Tick(object? sender, EventArgs e)
        {
            // 輸入校正(-90 到 270 )：每次進模糊前都 wrap
            phiF = WrapPhiToRange(phiF);

            //算theta
            double theta = ComputeTheta(xF, phiF);

            //算圖移動座標跟角度
            StepMove(ref xF, ref yF, ref phiF, theta);

            //圖座標 canvas更新
            Redraw();

            //軌跡更新
            AddTrailDot(CurrentXPx(), CurrentYPx());

            //textbox 資訊顯示
            Fuzzy_print_textBox.AppendText(
                $"xF={xF:F2}, yF={yF:F2}, uiPhi={FuzzyToUiPhi(phiF):F2}, phiF={phiF:F2}, θ={theta:F2}\n");
            Fuzzy_print_textBox.ScrollToEnd();

            if (Math.Abs(xF - TargetXF) <= XTol &&
                Math.Abs(phiF - TargetPhiF) <= PhiTol)
            {
                StopSim();
                Fuzzy_print_textBox.AppendText("STOP ✅ 達成目標\n");
            }
            else if(xF>=100||xF<=0)
            {
                StopSim();
                Fuzzy_print_textBox.AppendText("STOP 撞牆\n");
            }

        }

        //圖座標 canvas更新

        void Redraw()
        {
            UpdateArrow(CurrentXPx(), FuzzyToUiPhi(phiF), CurrentYPx());
        }

        //算圖X座標
        double CurrentXPx() => xF * Scale;

        //算圖Y座標 yF 向下+，所以像素就是 +（不要用減號）
        double CurrentYPx() => yBasePx - yF * Scale;

        // canvas更新
        void UpdateArrow(double xPx, double uiPhi, double yPx)
        {
            Canvas.SetLeft(ArrowImg, xPx - ArrowImg.Width / 2.0);
            Canvas.SetTop(ArrowImg, yPx - ArrowImg.Height / 2.0);

            // uiPhi(0=下) + 135(圖片校正)
            ArrowRotate.Angle = uiPhi + IMAGE_OFFSET_DEG;
        }

        //  軌跡 
        void AddTrailDot(double xPx, double yPx)
        {
            var dot = new Ellipse { Width = 2, Height = 2, Fill = Brushes.Blue };
            Canvas.SetLeft(dot, xPx - 2);
            Canvas.SetTop(dot, yPx - 2);
            fuzzy_print_Canvas.Children.Add(dot);
            trailDots.Add(dot);

            if (trailDots.Count > MaxTrailDots)
            {
                fuzzy_print_Canvas.Children.Remove(trailDots[0]);
                trailDots.RemoveAt(0);
            }
        }

        //清圖
        void ClearTrail()
        {
            foreach (var d in trailDots)
                fuzzy_print_Canvas.Children.Remove(d);
            trailDots.Clear();
        }

        //  角度轉換 (ui 根塗)
        static double UiToFuzzyPhi(double ui) => ui + UI_TO_FUZZY_OFFSET;
        static double FuzzyToUiPhi(double f) => f + FUZZY_TO_UI_OFFSET;

        // ★把角度固定到 [-90, 270)
        static double WrapPhiToRange(double phi)
        {
            while (phi < -90) phi += 360;
            while (phi >= 270) phi -= 360;
            return phi;
        }

        //  運動 
        static void StepMove(ref double x, ref double y, ref double phi, double theta)
        {
            const double r = 1.2;

            phi += theta;
            phi = WrapPhiToRange(phi);   // 防角度超過模糊範圍 

            double rad = phi * Math.PI / 180.0; //弧度

            // 算 X Y
            x += r * Math.Cos(rad);
            y += r * Math.Sin(rad);

            x = Clamp(x, 0, 100);//限制讀取(碰到邊於)
        }

        //  模糊系統
        static double Tri(double x, double a, double b, double c)//三角
        {
            if (x <= a || x >= c) return 0;
            if (Math.Abs(x - b) < 1e-9) return 1;
            if (x < b) return (x - a) / (b - a);
            return (c - x) / (c - b);
        }

        static double Trap(double x, double a, double b, double c, double d)//梯形
        {
            if (x <= a || x >= d) return 0;
            if (x >= b && x <= c) return 1;
            if (x < b) return (x - a) / (b - a);
            return (d - x) / (d - c);
        }

        static double Clamp(double v, double lo, double hi) => Math.Max(lo, Math.Min(hi, v));//限制最大最小範圍

        private static Dictionary<string, Func<double, double>> PhiSets = new()//定義角度模糊集
        {
            ["RB"] = (p) => Tri(p, -90, -37.5, 15),
            ["RU"] = (p) => Tri(p, -15, 15, 35),
            ["RV"] = (p) => Tri(p, 30, 60, 90),
            ["VE"] = (p) => Tri(p, 80, 90, 100),
            ["LV"] = (p) => Tri(p, 90, 100, 150),
            ["LU"] = (p) => Tri(p, 130, 160, 190),
            ["LB"] = (p) => Tri(p, 165, 217, 270),

        };

        private static Dictionary<string, Func<double, double>> XSets = new()//定義X模糊集
        {
            ["LE"] = (x) => Trap(x, 0, 0, 10, 35),
            ["LC"] = (x) => Tri(x, 30, 40, 50),
            ["CE"] = (x) => Tri(x, 45, 50, 55),
            ["RC"] = (x) => Tri(x, 50, 60, 70),
            ["RI"] = (x) => Trap(x, 65, 90, 100, 100),
        };

        private static Dictionary<string, Func<double, double>> ThetaSets = new()//定義 角度andX 模糊集
        {
            ["NB"] = (t) => Tri(t, -30, -30, -15),
            ["NM"] = (t) => Tri(t, -22.5, -15, -7.5),
            ["NS"] = (t) => Tri(t, -12.5, -7.5, 0),
            ["ZE"] = (t) => Tri(t, -7.5, 0, 7.5),
            ["PS"] = (t) => Tri(t, 0, 7.5, 12.5),
            ["PM"] = (t) => Tri(t, 7.5, 15, 22.5),
            ["PB"] = (t) => Tri(t, 15, 30, 30),
        };

        private static readonly Dictionary<(string phi, string x), string> Rules = new()// 定義 角度andX (字串跟值)
        {
            [("RB", "LE")] = "PS",
            [("RB", "LC")] = "PM",
            [("RB", "CE")] = "PM",
            [("RB", "RC")] = "PB",
            [("RB", "RI")] = "PB",

            [("RU", "LE")] = "NS",
            [("RU", "LC")] = "PS",
            [("RU", "CE")] = "PM",
            [("RU", "RC")] = "PB",
            [("RU", "RI")] = "PB",

            [("RV", "LE")] = "NM",
            [("RV", "LC")] = "NS",
            [("RV", "CE")] = "PS",
            [("RV", "RC")] = "PM",
            [("RV", "RI")] = "PB",

            [("VE", "LE")] = "NM",
            [("VE", "LC")] = "NM",
            [("VE", "CE")] = "ZE",
            [("VE", "RC")] = "PM",
            [("VE", "RI")] = "PM",

            [("LV", "LE")] = "NB",
            [("LV", "LC")] = "NM",
            [("LV", "CE")] = "NS",
            [("LV", "RC")] = "PS",
            [("LV", "RI")] = "PM",

            [("LU", "LE")] = "NB",
            [("LU", "LC")] = "NB",
            [("LU", "CE")] = "NM",
            [("LU", "RC")] = "NS",
            [("LU", "RI")] = "PS",

            [("LB", "LE")] = "NB",
            [("LB", "LC")] = "NB",
            [("LB", "CE")] = "NM",
            [("LB", "RC")] = "NM",
            [("LB", "RI")] = "NS",
        };

        public static double ComputeTheta(double x, double phi)
        {
            x = Clamp(x, 0, 100);
            phi = WrapPhiToRange(phi);  //  (-90,270)

            //算角度跟X模糊度
            var muPhi = PhiSets.ToDictionary(kv => kv.Key, kv => kv.Value(phi));
            var muX = XSets.ToDictionary(kv => kv.Key, kv => kv.Value(x));

            //角度 and 模糊度
            var outStrength = ThetaSets.Keys.ToDictionary(k => k, _ => 0.0);

            foreach (var p in muPhi.Keys)
                foreach (var xx in muX.Keys)
                {
                    double firing = Math.Min(muPhi[p], muX[xx]);
                    if (firing <= 0) continue;
                    //取最大 RULE
                    if (Rules.TryGetValue((p, xx), out string thetaLabel))
                        outStrength[thetaLabel] = Math.Max(outStrength[thetaLabel], firing);
                }

            //重心法推Theta
            const double tMin = -30, tMax = 30, step = 0.1;
            double num = 0.0, den = 0.0;

            for (double t = tMin; t <= tMax; t += step)
            {
                double muAgg = 0.0;
                foreach (var label in ThetaSets.Keys)
                {
                    double clipped = Math.Min(outStrength[label], ThetaSets[label](t));
                    if (clipped > muAgg) muAgg = clipped;
                }
                num += t * muAgg;
                den += muAgg;
            }

            return (den <= 1e-9) ? 0 : num / den;
        }
    }
}
