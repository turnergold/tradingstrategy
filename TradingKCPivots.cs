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
using NinjaTrader.Core;
using NinjaTrader.Gui;
using NinjaTrader.Gui.Chart;
using NinjaTrader.Gui.SuperDom;
using NinjaTrader.Data;
using NinjaTrader.NinjaScript;
using NinjaTrader.Core.FloatingPoint;
using NinjaTrader.NinjaScript.DrawingTools;
using SharpDX.DirectWrite;

#endregion

//This namespace holds Indicators in this folder and is required. Do not change it. 
namespace NinjaTrader.NinjaScript.Indicators.TradingKC_Indicator_Suite
{
	public class TradingKCPivots : Indicator
	{
		public TradingKCPivots()
		{
		}
		
		//Declarations
		
		private string versionString 	= "";
		private bool flag_1 			= false;
		private Pivots pivots2;
		private readonly List<int>		newSessionBarIdxArr		= new List<int>();
		
		private DateTime				cacheMonthlyEndDate		= Globals.MinDate;
		private DateTime				cacheSessionDate		= Globals.MinDate;
		private DateTime				cacheSessionEnd			= Globals.MinDate;
		private DateTime				cacheTime;
		private DateTime				cacheWeeklyEndDate		= Globals.MinDate;
		private DateTime				currentDate				= Globals.MinDate;
		private DateTime				currentMonth			= Globals.MinDate;
		private DateTime				currentWeek				= Globals.MinDate;
		private DateTime				sessionDateTmp			= Globals.MinDate;
		private SessionIterator			storedSession;
		private double					currentClose;
		
		private int						DayCounter;
		
		[Browsable(false)]
		public double CD50R3R2 => Values[14][0];
		[Browsable(false)]
		public double CD50R2R1 => Values[15][0];
		[Browsable(false)]
		public double CD50R1PP => Values[16][0];
		[Browsable(false)]
		public double CD50PPS1 => Values[17][0];
		[Browsable(false)]
		public double CD50S1S2 => Values[18][0];
		[Browsable(false)]
		public double CD50S2S3 => Values[19][0];

		
		public double GetDynamicPivot(int pivotIndex)
{
    if (pivotIndex < 20 || pivotIndex > 25)
        throw new ArgumentOutOfRangeException("pivotIndex", "Valid pivot indices are 20 through 25.");
    return Values[pivotIndex][0];
}

		
		protected override void OnStateChange()
		{
			if (State == State.SetDefaults)
			{
				Description									= "";
				Name										= "TradingKCPivots";
				Calculate									= Calculate.OnBarClose;
				IsAutoScale 								= false;
				IsOverlay									= true;
				DisplayInDataBox							= false;
				DrawOnPricePanel							= true;
				DrawHorizontalGridLines						= true;
				DrawVerticalGridLines						= true;
				PaintPriceMarkers							= true;
				ScaleJustification							= NinjaTrader.Gui.Chart.ScaleJustification.Right;
				//Disable this property if your indicator requires custom values that cumulate with each new market data event. 
				//See Help Guide for additional information.
				IsSuspendedWhileInactive					= true;
				
				pivotRangeType		 						= PivotRangeKC.Daily;
				priorDayHlc									= HLCCalculationModeKC.CalcFromIntradayData;
				userDefinedClose							= 0;
				userDefinedHigh		 						= 0;
				userDefinedLow		 						= 0;
				width				 						= 20;
				
				showPivotZones								= false;
				pivotZoneWidth								= 6;
				pivotZoneOpacity							= 30;
				
				AddPlot(Brushes.LimeGreen, "CD R3");	//0
				AddPlot(Brushes.LimeGreen, "CD R2");	//1
				AddPlot(Brushes.LimeGreen, "CD R1");	//2
				AddPlot(Brushes.Yellow, "CD PP");	//3
				AddPlot(Brushes.Red, "CD S1");	//4
				AddPlot(Brushes.Red, "CD S2");	//5
				AddPlot(Brushes.Red, "CD S3");	//6
				
				AddPlot(Brushes.LimeGreen, "PD R3");	//7
				AddPlot(Brushes.LimeGreen, "PD R2");	//8
				AddPlot(Brushes.LimeGreen, "PD R1");	// 9
				AddPlot(Brushes.Yellow, "PD PP");	//10
				AddPlot(Brushes.Red, "PD S1");	//11
				AddPlot(Brushes.Red, "PD S2");	//12
				AddPlot(Brushes.Red, "PD S3");	//13
				
				AddPlot(Brushes.White, "50% R3-R2");	//14
				AddPlot(Brushes.White, "50% R2-R1");	//15
				AddPlot(Brushes.White, "50% R1-PP");	//16
				AddPlot(Brushes.White, "50% PP-S1");	//17
				AddPlot(Brushes.White, "50% S1-S2");	//18
				AddPlot(Brushes.White, "50% S2-S3");	//19
				
				AddPlot(Brushes.White, "PD 50% R3-R2");	//20
				AddPlot(Brushes.White, "PD 50% R2-R1");	//21
				AddPlot(Brushes.White, "PD 50% R1-PP");	//22
				AddPlot(Brushes.White, "PD 50% PP-S1");	//23
				AddPlot(Brushes.White, "PD 50% S1-S2");	//24
				AddPlot(Brushes.White, "PD 50% S2-S3");	//25
				
				Plots[7].DashStyleHelper  = DashStyleHelper.Dash;
				Plots[8].DashStyleHelper  = DashStyleHelper.Dash;
				Plots[9].DashStyleHelper  = DashStyleHelper.Dash;
				Plots[10].DashStyleHelper  = DashStyleHelper.Dash;
				Plots[11].DashStyleHelper  = DashStyleHelper.Dash;
				Plots[12].DashStyleHelper  = DashStyleHelper.Dash;
				Plots[13].DashStyleHelper  = DashStyleHelper.Dash;
				
				Plots[20].DashStyleHelper  = DashStyleHelper.Dash;
				Plots[21].DashStyleHelper  = DashStyleHelper.Dash;
				Plots[22].DashStyleHelper  = DashStyleHelper.Dash;
				Plots[23].DashStyleHelper  = DashStyleHelper.Dash;
				Plots[24].DashStyleHelper  = DashStyleHelper.Dash;
				Plots[25].DashStyleHelper  = DashStyleHelper.Dash;
			}
			else if (State == State.Configure)
			{
			}
		}

		protected override void OnBarUpdate()
		{
			if(CurrentBar < 1) return;

			HLCCalculationMode hlcCalcMode = HLCCalculationMode.CalcFromIntradayData;
			if(priorDayHlc == HLCCalculationModeKC.DailyBars) hlcCalcMode = HLCCalculationMode.DailyBars;
			if(priorDayHlc == HLCCalculationModeKC.UserDefinedValues) hlcCalcMode = HLCCalculationMode.UserDefinedValues;
			
			PivotRange pivRangeType = PivotRange.Daily;
			if(pivotRangeType == PivotRangeKC.Monthly) pivRangeType = PivotRange.Monthly;
			if(pivotRangeType == PivotRangeKC.Weekly) pivRangeType = PivotRange.Weekly;
			
			Values[0][0] = Pivots(pivRangeType, hlcCalcMode, userDefinedClose, userDefinedHigh, userDefinedLow, width).R3[0];
			Values[1][0] = Pivots(pivRangeType, hlcCalcMode, userDefinedClose, userDefinedHigh, userDefinedLow, width).R2[0];
			Values[2][0] = Pivots(pivRangeType, hlcCalcMode, userDefinedClose, userDefinedHigh, userDefinedLow, width).R1[0];
			Values[3][0] = Pivots(pivRangeType, hlcCalcMode, userDefinedClose, userDefinedHigh, userDefinedLow, width).Pp[0];
			Values[4][0] = Pivots(pivRangeType, hlcCalcMode, userDefinedClose, userDefinedHigh, userDefinedLow, width).S1[0];
			Values[5][0] = Pivots(pivRangeType, hlcCalcMode, userDefinedClose, userDefinedHigh, userDefinedLow, width).S2[0];
			Values[6][0] = Pivots(pivRangeType, hlcCalcMode, userDefinedClose, userDefinedHigh, userDefinedLow, width).S3[0];
			
			/*
			// Replaced below with lines above to get around conflict with PivotRangeType and HLCCalulationMode in @Pivots indicator
			Values[0][0] = Pivots(pivotRangeType, priorDayHlc, userDefinedClose, userDefinedHigh, userDefinedLow, width).R3[0];
			Values[1][0] = Pivots(pivotRangeType, priorDayHlc, userDefinedClose, userDefinedHigh, userDefinedLow, width).R2[0];
			Values[2][0] = Pivots(pivotRangeType, priorDayHlc, userDefinedClose, userDefinedHigh, userDefinedLow, width).R1[0];
			Values[3][0] = Pivots(pivotRangeType, priorDayHlc, userDefinedClose, userDefinedHigh, userDefinedLow, width).Pp[0];
			Values[4][0] = Pivots(pivotRangeType, priorDayHlc, userDefinedClose, userDefinedHigh, userDefinedLow, width).S1[0];
			Values[5][0] = Pivots(pivotRangeType, priorDayHlc, userDefinedClose, userDefinedHigh, userDefinedLow, width).S2[0];
			Values[6][0] = Pivots(pivotRangeType, priorDayHlc, userDefinedClose, userDefinedHigh, userDefinedLow, width).S3[0];
			*/
			
			Values[14][0] = (Values[0][0] + Values[1][0])*0.5;
			Values[15][0] = (Values[1][0] + Values[2][0])*0.5;
			Values[16][0] = (Values[2][0] + Values[3][0])*0.5;
			Values[17][0] = (Values[3][0] + Values[4][0])*0.5;
			Values[18][0] = (Values[4][0] + Values[5][0])*0.5;
			Values[19][0] = (Values[5][0] + Values[6][0])*0.5;
		
			if(Bars.IsFirstBarOfSession) 
			{
				Values[7][0] = Values[0][1];
				Values[8][0] = Values[1][1];
				Values[9][0] = Values[2][1];
				Values[10][0] = Values[3][1];
				Values[11][0] = Values[4][1];
				Values[12][0] = Values[5][1];
				Values[13][0] = Values[6][1];	
				
				Values[20][0] = Values[14][1];
				Values[21][0] = Values[15][1];
				Values[22][0] = Values[16][1];
				Values[23][0] = Values[17][1];
				Values[24][0] = Values[18][1];
				Values[25][0] = Values[19][1];
				
				flag_1 = true;
				
			} 
			else if(flag_1)
			{
				Values[7][0] = Values[7][1];
				Values[8][0] = Values[8][1];
				Values[9][0] = Values[9][1];
				Values[10][0] = Values[10][1];
				Values[11][0] = Values[11][1];
				Values[12][0] = Values[12][1];
				Values[13][0] = Values[13][1];
				
				Values[20][0] = Values[20][1];
				Values[21][0] = Values[21][1];
				Values[22][0] = Values[22][1];
				Values[23][0] = Values[23][1];
				Values[24][0] = Values[24][1];
				Values[25][0] = Values[25][1];
			} 
			else 
			{
				Values[7][0] = 0;
				Values[8][0] = 0;
				Values[9][0] = 0;
				Values[10][0] = 0;
				Values[11][0] = 0;
				Values[12][0] = 0;
				Values[13][0] = 0;
				
				Values[20][0] = 0;
				Values[21][0] = 0;
				Values[22][0] = 0;
				Values[23][0] = 0;
				Values[24][0] = 0;
				Values[25][0] = 0;
			}
			
			if(showPivotZones)
			{
				if(Bars.IsFirstBarOfSession) DayCounter++;
				for(int i = 0; i <= 25; i++)
				{
					if(Values[i][0] == 0) continue;
					Draw.Rectangle(this,"Pivot Zone " + DayCounter.ToString() + " " + i.ToString(),false,Bars.BarsSinceNewTradingDay,Values[i][0]+(pivotZoneWidth/2),0,Values[i][0]-(pivotZoneWidth/2),Brushes.Transparent,Plots[i].Brush,pivotZoneOpacity);				}
			}
		}
		
		
		#region Misc
		private DateTime GetLastBarSessionDate(DateTime time, PivotRange pivotRange)
		{
			// Check the time[0] against the previous session end
			if (time > cacheSessionEnd)
			{
				if (Bars.BarsType.IsIntraday)
				{
					// Make use of the stored session iterator to find the next session...
					storedSession.GetNextSession(time, true);
					// Store the actual session's end datetime as the session
					cacheSessionEnd = storedSession.ActualSessionEnd;
					// We need to convert that time from the session to the users time zone settings
					sessionDateTmp = TimeZoneInfo.ConvertTime(cacheSessionEnd.AddSeconds(-1), Globals.GeneralOptions.TimeZoneInfo, Bars.TradingHours.TimeZoneInfo).Date;
				}
				else
					sessionDateTmp = time.Date;
			}

			if (pivotRange == PivotRange.Daily)
			{
				if (sessionDateTmp != cacheSessionDate)
				{
					if (newSessionBarIdxArr.Count == 0 || newSessionBarIdxArr.Count > 0 && CurrentBar > newSessionBarIdxArr[newSessionBarIdxArr.Count - 1])
						newSessionBarIdxArr.Add(CurrentBar);
					cacheSessionDate = sessionDateTmp;
				}
				return sessionDateTmp;
			}

			DateTime tmpWeeklyEndDate = RoundUpTimeToPeriodTime(sessionDateTmp, PivotRange.Weekly);
			if (pivotRange == PivotRange.Weekly)
			{
				if (tmpWeeklyEndDate != cacheWeeklyEndDate)
				{
					if (newSessionBarIdxArr.Count == 0 || newSessionBarIdxArr.Count > 0 && CurrentBar > newSessionBarIdxArr[newSessionBarIdxArr.Count - 1])
						newSessionBarIdxArr.Add(CurrentBar);
					cacheWeeklyEndDate = tmpWeeklyEndDate;
				}
				return tmpWeeklyEndDate;
			}

			DateTime tmpMonthlyEndDate = RoundUpTimeToPeriodTime(sessionDateTmp, PivotRange.Monthly);
			if (tmpMonthlyEndDate != cacheMonthlyEndDate)
			{
				if (newSessionBarIdxArr.Count == 0 || newSessionBarIdxArr.Count > 0 && CurrentBar > newSessionBarIdxArr[newSessionBarIdxArr.Count - 1])
					newSessionBarIdxArr.Add(CurrentBar);
				cacheMonthlyEndDate = tmpMonthlyEndDate;
			}
			return tmpMonthlyEndDate;
		}

		private DateTime RoundUpTimeToPeriodTime(DateTime time, PivotRange pivotRange)
		{
			if (pivotRange == PivotRange.Weekly)
				return Gui.Tools.Extensions.GetEndOfWeekTime(time);
			if (pivotRange == PivotRange.Monthly)
				return Gui.Tools.Extensions.GetEndOfMonthTime(time);
			return time;
		}

		protected override void OnRender(ChartControl chartControl, ChartScale chartScale)
		{
			
			 base.OnRender(chartControl, chartScale);
			// Set text to chart label color and font
			TextFormat	textFormat			= chartControl.Properties.LabelFont.ToDirectWriteTextFormat();

			// Loop through each Plot Values on the chart
			for (int seriesCount = 0; seriesCount < Values.Length; seriesCount++)
			{
				double	y					= -1;
				double	startX				= -1;
				double	endX				= -1;
				int		firstBarIdxToPaint	= -1;
				int		firstBarPainted		= ChartBars.FromIndex;
				int		lastBarPainted		= ChartBars.ToIndex;
				Plot	plot				= Plots[seriesCount];

				for (int i = newSessionBarIdxArr.Count - 1; i >= 0; i--)
				{
					int prevSessionBreakIdx = newSessionBarIdxArr[i];
					if (prevSessionBreakIdx <= lastBarPainted)
					{
						firstBarIdxToPaint = prevSessionBreakIdx;
						break;
					}
				}

				// Loop through visble bars to render plot values
				for (int idx = lastBarPainted; idx >= Math.Max(firstBarPainted, lastBarPainted - width); idx--)
				{
					if (idx < firstBarIdxToPaint)
						break;

					startX		= chartControl.GetXByBarIndex(ChartBars, idx);
					endX		= chartControl.GetXByBarIndex(ChartBars, lastBarPainted);
					double val	= Values[seriesCount].GetValueAt(idx);
					y			= chartScale.GetYByValue(val);
				}

//				// Draw pivot lines
				Point startPoint	= new Point(startX, y);
				Point endPoint		= new Point(endX, y);
				RenderTarget.DrawLine(startPoint.ToVector2(), endPoint.ToVector2(), plot.BrushDX, plot.Width, plot.StrokeStyle);

				// Draw pivot text
				TextLayout textLayout = new TextLayout(Globals.DirectWriteFactory, plot.Name, textFormat, ChartPanel.W, textFormat.FontSize);
				RenderTarget.DrawTextLayout(startPoint.ToVector2(), textLayout, plot.BrushDX);
				textLayout.Dispose();
			}
			textFormat.Dispose();
		}
		#endregion
		
		#region Properties

		[Browsable(false)][XmlIgnore] public Series<double> CDR3 		{ get { return Values[0]; } }
		[Browsable(false)][XmlIgnore] public Series<double> CDR2		{ get { return Values[1]; }	}
		[Browsable(false)][XmlIgnore] public Series<double> CDR1		{ get { return Values[2]; }	}
		[Browsable(false)][XmlIgnore] public Series<double> CDPP		{ get { return Values[3]; }	}
		[Browsable(false)][XmlIgnore] public Series<double> CDS1		{ get { return Values[4]; }	}
		[Browsable(false)][XmlIgnore] public Series<double> CDS2		{ get { return Values[5]; }	}
		[Browsable(false)][XmlIgnore] public Series<double> CDS3		{ get { return Values[6]; }	}
		[Browsable(false)][XmlIgnore] public Series<double> PDR3		{ get { return Values[7]; }	}
		[Browsable(false)][XmlIgnore] public Series<double> PDR2		{ get { return Values[8]; }	}
		[Browsable(false)][XmlIgnore] public Series<double> PDR1		{ get { return Values[9]; }	}
		[Browsable(false)][XmlIgnore] public Series<double> PDPP		{ get { return Values[10]; } }
		[Browsable(false)][XmlIgnore] public Series<double> PDS1		{ get { return Values[11]; } }
		[Browsable(false)][XmlIgnore] public Series<double> PDS2		{ get { return Values[12]; } }
		[Browsable(false)][XmlIgnore] public Series<double> PDS3		{ get { return Values[13]; } }
		[Browsable(false)][XmlIgnore] public Series<double> R3R2		{ get { return Values[14]; } }
		[Browsable(false)][XmlIgnore] public Series<double> R2R1		{ get { return Values[15]; } }
		[Browsable(false)][XmlIgnore] public Series<double> R1PP		{ get { return Values[16]; } }
		[Browsable(false)][XmlIgnore] public Series<double> PPS1		{ get { return Values[17]; } }
		[Browsable(false)][XmlIgnore] public Series<double> PPS2		{ get { return Values[18]; } }
		[Browsable(false)][XmlIgnore] public Series<double> PPS3		{ get { return Values[19]; } }
		
		[Browsable(false)][XmlIgnore] public Series<double> PD50R3R2	{ get { return Values[20]; } }
		[Browsable(false)][XmlIgnore] public Series<double> PD50R2R1	{ get { return Values[21]; } }
		[Browsable(false)][XmlIgnore] public Series<double> PD50R1PP	{ get { return Values[22]; } }
		[Browsable(false)][XmlIgnore] public Series<double> PD50PPS1	{ get { return Values[23]; } }
		[Browsable(false)][XmlIgnore] public Series<double> PD50S1S2	{ get { return Values[24]; } }
		[Browsable(false)][XmlIgnore] public Series<double> PD50S2S3	{ get { return Values[25]; } }

		[NinjaScriptProperty]
		[Display(ResourceType = typeof(Custom.Resource), Name = "PivotRange", GroupName = "NinjaScriptParameters", Order = 0)]
		public PivotRangeKC pivotRangeType { get; set; }

		[NinjaScriptProperty]
		[Display(ResourceType = typeof(Custom.Resource), Name = "HLCCalculationMode", GroupName = "NinjaScriptParameters", Order = 1)]
		[RefreshProperties(RefreshProperties.All)] // Update UI when value is changed
		public HLCCalculationModeKC priorDayHlc
		{ get; set; }

		[NinjaScriptProperty]
		[Display(ResourceType = typeof(Custom.Resource), Name = "UserDefinedClose", GroupName = "NinjaScriptParameters", Order = 2)]
		public double userDefinedClose { get; set; }

		[NinjaScriptProperty]
		[Display(ResourceType = typeof(Custom.Resource), Name = "UserDefinedHigh", GroupName = "NinjaScriptParameters", Order = 3)]
		public double userDefinedHigh { get; set; }

		[NinjaScriptProperty]
		[Display(ResourceType = typeof(Custom.Resource), Name = "UserDefinedLow", GroupName = "NinjaScriptParameters", Order = 4)]
		public double userDefinedLow { get; set; }

		[NinjaScriptProperty]
		[Display(ResourceType = typeof(Custom.Resource), Name = "Width", GroupName = "NinjaScriptParameters", Order = 5)]
		public int width { get; set; }
		
		[NinjaScriptProperty]
		[Display(ResourceType = typeof(Custom.Resource), Name = "Show Pivot Zones", GroupName = "NinjaScriptParameters", Order = 10)]
		public bool showPivotZones { get; set; }

		[NinjaScriptProperty]
		[Display(ResourceType = typeof(Custom.Resource), Name = "Zone Area Width", GroupName = "NinjaScriptParameters", Order = 11)]
		public double pivotZoneWidth { get; set; }
		
		[NinjaScriptProperty]
		[Range(0, 100)][Display(ResourceType = typeof(Custom.Resource), Name = "Zone Area Opacity", GroupName = "NinjaScriptParameters", Order = 12)]
		public int pivotZoneOpacity { get; set; }
		
		//[Range(1, int.MaxValue), NinjaScriptProperty]
		//[Display(ResourceType = typeof(Custom.Resource), Name = "Medium Period", GroupName = "NinjaScriptStrategyParameters", Order = 0)]
		//public int ema2_period
		//{ get; set; }
		
		#endregion
	}
}

public enum HLCCalculationModeKC
{
	CalcFromIntradayData,
	DailyBars,
	UserDefinedValues
}

public enum PivotRangeKC
{
	Daily,
	Weekly,
	Monthly,
}

#region NinjaScript generated code. Neither change nor remove.

namespace NinjaTrader.NinjaScript.Indicators
{
	public partial class Indicator : NinjaTrader.Gui.NinjaScript.IndicatorRenderBase
	{
		private TradingKC_Indicator_Suite.TradingKCPivots[] cacheTradingKCPivots;
		public TradingKC_Indicator_Suite.TradingKCPivots TradingKCPivots(PivotRangeKC pivotRangeType, HLCCalculationModeKC priorDayHlc, double userDefinedClose, double userDefinedHigh, double userDefinedLow, int width, bool showPivotZones, double pivotZoneWidth, int pivotZoneOpacity)
		{
			return TradingKCPivots(Input, pivotRangeType, priorDayHlc, userDefinedClose, userDefinedHigh, userDefinedLow, width, showPivotZones, pivotZoneWidth, pivotZoneOpacity);
		}

		public TradingKC_Indicator_Suite.TradingKCPivots TradingKCPivots(ISeries<double> input, PivotRangeKC pivotRangeType, HLCCalculationModeKC priorDayHlc, double userDefinedClose, double userDefinedHigh, double userDefinedLow, int width, bool showPivotZones, double pivotZoneWidth, int pivotZoneOpacity)
		{
			if (cacheTradingKCPivots != null)
				for (int idx = 0; idx < cacheTradingKCPivots.Length; idx++)
					if (cacheTradingKCPivots[idx] != null && cacheTradingKCPivots[idx].pivotRangeType == pivotRangeType && cacheTradingKCPivots[idx].priorDayHlc == priorDayHlc && cacheTradingKCPivots[idx].userDefinedClose == userDefinedClose && cacheTradingKCPivots[idx].userDefinedHigh == userDefinedHigh && cacheTradingKCPivots[idx].userDefinedLow == userDefinedLow && cacheTradingKCPivots[idx].width == width && cacheTradingKCPivots[idx].showPivotZones == showPivotZones && cacheTradingKCPivots[idx].pivotZoneWidth == pivotZoneWidth && cacheTradingKCPivots[idx].pivotZoneOpacity == pivotZoneOpacity && cacheTradingKCPivots[idx].EqualsInput(input))
						return cacheTradingKCPivots[idx];
			return CacheIndicator<TradingKC_Indicator_Suite.TradingKCPivots>(new TradingKC_Indicator_Suite.TradingKCPivots(){ pivotRangeType = pivotRangeType, priorDayHlc = priorDayHlc, userDefinedClose = userDefinedClose, userDefinedHigh = userDefinedHigh, userDefinedLow = userDefinedLow, width = width, showPivotZones = showPivotZones, pivotZoneWidth = pivotZoneWidth, pivotZoneOpacity = pivotZoneOpacity }, input, ref cacheTradingKCPivots);
		}
	}
}

namespace NinjaTrader.NinjaScript.MarketAnalyzerColumns
{
	public partial class MarketAnalyzerColumn : MarketAnalyzerColumnBase
	{
		public Indicators.TradingKC_Indicator_Suite.TradingKCPivots TradingKCPivots(PivotRangeKC pivotRangeType, HLCCalculationModeKC priorDayHlc, double userDefinedClose, double userDefinedHigh, double userDefinedLow, int width, bool showPivotZones, double pivotZoneWidth, int pivotZoneOpacity)
		{
			return indicator.TradingKCPivots(Input, pivotRangeType, priorDayHlc, userDefinedClose, userDefinedHigh, userDefinedLow, width, showPivotZones, pivotZoneWidth, pivotZoneOpacity);
		}

		public Indicators.TradingKC_Indicator_Suite.TradingKCPivots TradingKCPivots(ISeries<double> input , PivotRangeKC pivotRangeType, HLCCalculationModeKC priorDayHlc, double userDefinedClose, double userDefinedHigh, double userDefinedLow, int width, bool showPivotZones, double pivotZoneWidth, int pivotZoneOpacity)
		{
			return indicator.TradingKCPivots(input, pivotRangeType, priorDayHlc, userDefinedClose, userDefinedHigh, userDefinedLow, width, showPivotZones, pivotZoneWidth, pivotZoneOpacity);
		}
	}
}

namespace NinjaTrader.NinjaScript.Strategies
{
	public partial class Strategy : NinjaTrader.Gui.NinjaScript.StrategyRenderBase
	{
		public Indicators.TradingKC_Indicator_Suite.TradingKCPivots TradingKCPivots(PivotRangeKC pivotRangeType, HLCCalculationModeKC priorDayHlc, double userDefinedClose, double userDefinedHigh, double userDefinedLow, int width, bool showPivotZones, double pivotZoneWidth, int pivotZoneOpacity)
		{
			return indicator.TradingKCPivots(Input, pivotRangeType, priorDayHlc, userDefinedClose, userDefinedHigh, userDefinedLow, width, showPivotZones, pivotZoneWidth, pivotZoneOpacity);
		}

		public Indicators.TradingKC_Indicator_Suite.TradingKCPivots TradingKCPivots(ISeries<double> input , PivotRangeKC pivotRangeType, HLCCalculationModeKC priorDayHlc, double userDefinedClose, double userDefinedHigh, double userDefinedLow, int width, bool showPivotZones, double pivotZoneWidth, int pivotZoneOpacity)
		{
			return indicator.TradingKCPivots(input, pivotRangeType, priorDayHlc, userDefinedClose, userDefinedHigh, userDefinedLow, width, showPivotZones, pivotZoneWidth, pivotZoneOpacity);
		}
	}
}

#endregion
