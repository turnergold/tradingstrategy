#region Using declarations
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Xml.Serialization;
using NinjaTrader.Cbi;
using NinjaTrader.Gui;
using NinjaTrader.Gui.Chart;
using NinjaTrader.Gui.SuperDom;
using NinjaTrader.Data;
using NinjaTrader.NinjaScript;
using NinjaTrader.Core.FloatingPoint;
using NinjaTrader.NinjaScript.DrawingTools;
#endregion

public enum cMode
{
	SMA, Slope
}

namespace NinjaTrader.NinjaScript.Indicators.TradingKC_Indicator_Suite
{
	/// <summary>
	/// Exponential Moving Average. The Exponential Moving Average is an indicator that
	/// shows the average value of a security's price over a period of time. When calculating
	/// a moving average. The EMA applies more weight to recent prices than the SMA.
	/// </summary>
	public class TradingKCTrend : Indicator
	{
		public TradingKCTrend()
		{
		}
		
		private const string version = "1.00.2";
		private const string GroupParameters = "Parameters            v" + version;
		
		private SMA SMA1;
		
		private cMode ma = cMode.Slope;
		[NinjaScriptProperty][Display(ResourceType = typeof(Custom.Resource), Name="Trend Type",  GroupName = GroupParameters, Order=1)]
        public cMode Ma
        {
           get{return ma;}
           set{ma = value;}
        }
		
		protected override void OnStateChange()
		{
			if (State == State.SetDefaults)
			{
				Description					= "TradingKCTrend";
				Name						= "TradingKCTrend";
				IsAutoScale					= false;
				IsOverlay					= true;
				IsSuspendedWhileInactive	= true;
				Period						= 50;
				ColorUp						= Brushes.Green;
				ColorDown					= Brushes.Red;
				
				SMA1 						= SMA(Period);
				AddPlot(Brushes.Blue, NinjaTrader.Custom.Resource.NinjaScriptIndicatorNameSMA);
				AddPlot(Brushes.Blue, "Trend");
				
			}
			else if (State == State.Configure)
			{
			}
		}

		protected override void OnBarUpdate()
		{
			if(ma == cMode.SMA)
			{
				if(CurrentBar > -1 && SMA1.IsValidDataPointAt(CurrentBar))
				{
					Values[0][0] = SMA1[0];

					if(IsRising(Value))
					{
						PlotBrushes[0][0] = ColorUp;
						BarBrush = ColorUp;
						Values[1][0] = 1;
						Trend[0] = 1;
					}
					else if (IsFalling(Value))
					{
						PlotBrushes[0][0] = ColorDown;
						BarBrush = ColorDown;
						Values[1][0] = -1;
						Trend[0] = -1;
					}
					else
					{	
						PlotBrushes[0][0] = Brushes.Yellow;
						BarBrush = Brushes.Yellow;
						Values[1][0] = 0;
						
						Print("The Values [1][0] is assigned to zero because the chart neither fell nor rose..."); 
					}
				}
			}
			
			if(ma == cMode.Slope)
			{
				if(CurrentBar > Period + 1)
				{
					double sl = SlopeAngleV1(Period)[0];
					Values[0][0] = SMA1[0];
					PlotBrushes[0][0] = Brushes.Transparent;
	
					
					if (sl > 0)
					{
						BarBrush = ColorUp;
						Values[1][0] = 1;
						Trend[0] = 1;
					}
					else if (sl < 0)
					{
						//PlotBrushes[0][0] = ColorDown;
						BarBrush = ColorDown;
						Values[1][0] = -1;
						Trend[0] = -1;
					}
					else
					{	

						// TJ: 4_17_2023 10:03PM
						//     Adding yellow to the bars for doji pattern
						BarBrush = Brushes.Yellow;
						Values[1][0] = 0;
						
					}
				}
			}
		}

		#region Properties

		[Browsable(false)][XmlIgnore()] public 	Series<double> Trend		{ get { return Values[0]; } }
		
		[NinjaScriptProperty]
		[Display(ResourceType = typeof(Custom.Resource), Name = "Period", GroupName = GroupParameters, Order = 2)]
		public int Period { get; set; }		

		[XmlIgnore]	
		[Display(ResourceType = typeof(Custom.Resource), Name = "Color Up", GroupName = GroupParameters, Order = 3)]
		public Brush ColorUp { get; set; }
		[Browsable(false)]
		public string ColorUpSerializable
		{
			get { return Serialize.BrushToString(ColorUp); }
			set { ColorUp = Serialize.StringToBrush(value); }
		}
		
		[XmlIgnore]	
		[Display(ResourceType = typeof(Custom.Resource), Name = "Color Down", GroupName = GroupParameters, Order = 4)]
		public Brush ColorDown { get; set; }
		[Browsable(false)]
		public string ColorDownSerializable
		{
			get { return Serialize.BrushToString(ColorDown); }
			set { ColorDown = Serialize.StringToBrush(value); }
		}		
		#endregion
	}
}

#region NinjaScript generated code. Neither change nor remove.

namespace NinjaTrader.NinjaScript.Indicators
{
	public partial class Indicator : NinjaTrader.Gui.NinjaScript.IndicatorRenderBase
	{
		private TradingKC_Indicator_Suite.TradingKCTrend[] cacheTradingKCTrend;
		public TradingKC_Indicator_Suite.TradingKCTrend TradingKCTrend(cMode ma, int period)
		{
			return TradingKCTrend(Input, ma, period);
		}

		public TradingKC_Indicator_Suite.TradingKCTrend TradingKCTrend(ISeries<double> input, cMode ma, int period)
		{
			if (cacheTradingKCTrend != null)
				for (int idx = 0; idx < cacheTradingKCTrend.Length; idx++)
					if (cacheTradingKCTrend[idx] != null && cacheTradingKCTrend[idx].Ma == ma && cacheTradingKCTrend[idx].Period == period && cacheTradingKCTrend[idx].EqualsInput(input))
						return cacheTradingKCTrend[idx];
			return CacheIndicator<TradingKC_Indicator_Suite.TradingKCTrend>(new TradingKC_Indicator_Suite.TradingKCTrend(){ Ma = ma, Period = period }, input, ref cacheTradingKCTrend);
		}
	}
}

namespace NinjaTrader.NinjaScript.MarketAnalyzerColumns
{
	public partial class MarketAnalyzerColumn : MarketAnalyzerColumnBase
	{
		public Indicators.TradingKC_Indicator_Suite.TradingKCTrend TradingKCTrend(cMode ma, int period)
		{
			return indicator.TradingKCTrend(Input, ma, period);
		}

		public Indicators.TradingKC_Indicator_Suite.TradingKCTrend TradingKCTrend(ISeries<double> input , cMode ma, int period)
		{
			return indicator.TradingKCTrend(input, ma, period);
		}
	}
}

namespace NinjaTrader.NinjaScript.Strategies
{
	public partial class Strategy : NinjaTrader.Gui.NinjaScript.StrategyRenderBase
	{
		public Indicators.TradingKC_Indicator_Suite.TradingKCTrend TradingKCTrend(cMode ma, int period)
		{
			return indicator.TradingKCTrend(Input, ma, period);
		}

		public Indicators.TradingKC_Indicator_Suite.TradingKCTrend TradingKCTrend(ISeries<double> input , cMode ma, int period)
		{
			return indicator.TradingKCTrend(input, ma, period);
		}
	}
}

#endregion
