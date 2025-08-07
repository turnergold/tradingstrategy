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
using NinjaTrader.Gui.Tools;
using NinjaTrader.Data;
using NinjaTrader.NinjaScript;
using NinjaTrader.Core.FloatingPoint;
using NinjaTrader.NinjaScript.Indicators;
using NinjaTrader.NinjaScript.DrawingTools;
#endregion

namespace NinjaTrader.NinjaScript.Strategies
{
	
	 public enum OnOff
    {
        On,
        Off
    }
	
	[Gui.CategoryOrder("Setup", -300)]
	[Gui.CategoryOrder("Time Range", 0)]
	[Gui.CategoryOrder("Profit and Loss", 1)]
	[Gui.CategoryOrder("Trade Setups", 2)]
	[Gui.CategoryOrder("Indicators", 5)]
	[Gui.CategoryOrder("HTF Strategy Options", 7)]
	[Gui.CategoryOrder("Pivots Options", 10)]
	
	public class TradingKCStrategy : Strategy, ICustomTypeDescriptor
	{
		#region Developers Notes
		// Re-Write begins 7-11-24 using ChatGPT, Strategy currently runs at 18% win rate or less. This is due to OD, not the strategy. He delivered 1.2.1, I'll finish it.
		// v1.2.2 is a complete rewrite of UI which was a complete mess. It also removes the ReSubmitOrder function which never worked properly anyway.
		// v1.2.3 is a complete rewrite of the E1 Trade with optimization. Beg. 08.27.2024 Completed 10.11.2024. Optimization ongoing. Optimization complete 11.29.24
		/* v1.2.4 10.11.24 addresses several issues in ExCon and strategy, waves and cycles are not being called stored. Added in the coding to store and call these values. 
		This allows me to finally incorporate these values into the E1. It will finally NOT trade when a cycle is present*/
		/* v1.2.5 is a complete rewrite of the F1 Trade. Begining 12.16.24. First major issue was expFValue. that had to be reassigned to cycles instead of just the fplot. 
		Next I had to add in the htf stochastics filter. Coding complete 12-27-24 and Optimization is beginning for the F1. */
		//Strategy win rate increased to 28%-55% depending on setup and instrument and has a 50.24% win rate in NQ, CL, ES and GC using full strategy.
		
		#endregion
		
		#region VersionControl
		
        private string productVersion = "1.2.5";	
		private string productDate = "";
        private const string productName = "Trading Strategy";
		
        public override string DisplayName
        {			
            get{return string.Format("{0} {1} ", productName, productVersion); }
        }
		
        #endregion
		
		#region Variables
		
		private int		Long = 1, Short = -1;
		private int		BESignalBar;
		private double 	lowestLow, highestHigh; 
		private bool	StopMovedToBE, Above50, Below50;
		
		private int 	eSignalBarNumber;
		private double 	eSignalTrend, eSignalBar, eSignalPrice, eSignalLongPrice, eSignalShortPrice;
		private bool	eLongCondition, eShortCondition;
		private string 	eSignalCycle, eSignalWave, eSignalText, eSignalText2;
		
		private int 	fSignalBarNumber;
		private double 	fSignalTrend, fSignalBar, fSignalLongPrice, fSignalShortPrice;
		private bool	fLongCondition, fShortCondition;
		private string 	fSignalCycle, fSignalWave, fSignalText, fSignalText2;
		
		private int 	f2RevSignalBarNumber;
		private double 	f2RevSignalTrend, f2RevSignalBar, f2RevSignalLongPrice, f2RevSignalShortPrice;
		private bool	f2RevLongCondition, f2RevShortCondition;
		private string 	f2RevSignalCycle, f2RevSignalWave, f2RevSignalText, f2RevSignalText2;
		
		private int 	p1SignalBarNumber;
		private double 	p1SignalTrend, p1SignalBar, p1SignalLongPrice, p1SignalShortPrice, p1SignalPrice;
		private bool	p1LongCondition, p1ShortCondition;
		private string 	p1SignalCycle, p1SignalWave, p1SignalText, p1SignalText2;
		
		private Order	EOrder1, EOrder2, EOrder3, EOrder4, EOrder5;
		private Order	FOrder1, FOrder2, FOrder3, FOrder4, FOrder5;
		private Order	F2RevOrder1, F2RevOrder2, F2RevOrder3, F2RevOrder4, F2RevOrder5;
		private Order	P1Order1, P1Order2, P1Order3, P1Order4, P1Order5;
		
		private int 	TradeCount = 0;
		private double 	WinningPercentage, WTrades, LTrades, TTrades, TotalNet, PFactor, AvgTrade;
		
		private NinjaTrader.NinjaScript.Indicators.TradingKC_Indicator_Suite.TradingKCPivots KCPivots;

		private double[]	pivotTargets = new double[26];
		private double 		T2price, T3price, T4price, T5price, allTargetsPrice;
		private double		lastT5price, lastAllTargetsPrice;
		private double[] 	entryPivots = new double[26];

		private int			LastESignalBar, LastFSignalBar;
		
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
		[Browsable(false)]
		public double PD50R3R2 => Values[20][0];
		[Browsable(false)]
		public double PD50R2R1 => Values[21][0];
		[Browsable(false)]
		public double PD50R1PP => Values[22][0];
		[Browsable(false)]
		public double PD50PPS1 => Values[23][0];
		[Browsable(false)]
		public double PD50S1S2 => Values[24][0];
		[Browsable(false)]
		public double PD50S2S3 => Values[25][0]; 

		#endregion
		
		#region OnStateChange
		protected override void OnStateChange()
		{
			if (State == State.SetDefaults)
			{
				Description									= @"Trading Strategy";
				Name										= "Trading Strategy";
				Calculate									= Calculate.OnPriceChange;
				EntriesPerDirection							= 11;
				EntryHandling								= EntryHandling.AllEntries;
				IsExitOnSessionCloseStrategy				= true;
				ExitOnSessionCloseSeconds					= 30;
				IsFillLimitOnTouch							= true;
				MaximumBarsLookBack							= MaximumBarsLookBack.TwoHundredFiftySix;
				OrderFillResolution							= OrderFillResolution.Standard;
				Slippage									= 0;
				StartBehavior								= StartBehavior.WaitUntilFlat;
				TimeInForce									= TimeInForce.Gtc;
				TraceOrders									= false;
				RealtimeErrorHandling						= RealtimeErrorHandling.StopCancelClose;
				StopTargetHandling							= StopTargetHandling.PerEntryExecution;
				BarsRequiredToTrade							= 20;
				
				IsInstantiatedOnEachOptimizationIteration	= true;
				
				CheckETrade					= OnOff.On;
				CheckFTrade					= OnOff.On;
				CheckF2ReversalTrade		= OnOff.On;
				CheckP1Trade				= OnOff.On;
				
				TradeLong					= true;
				TradeShort					= true;
				
				Ma 							= cMode.Slope;
				Strength 					= 1;
				MAPeriod 					= 50;
				StochD 						= 3;
				StochK 						= 7;
				StochS 						= 3;
				StochThreshold55 			= 55;
				StochThreshold45 			= 45;
				
				//MACD parameters
				Fast						= 3;
				Slow						= 10;
				Smooth						= 16;
				
				//MACD OBOS filter parameters
				ttf_UseMacdFilter			= true;
				ttf_Fast					= Fast;
				ttf_Slow					= Slow;
				ttf_Smooth					= Smooth;
				ttf_UpperThreshold			= 2;
				ttf_LowerThreshold			= -2;
				
				//HTF Options
				UseHTF						= true;
				htf_UseTrendFilter			= true;
				htf_BarType					= BarsPeriodType.Minute;
				htf_BaseBarType				= BarsPeriodType.Minute;
				htf_Period 					= 60;
				htf_UseMacdFilter			= true;
				htf_Fast					= Fast;
				htf_Slow					= Slow;
				htf_Smooth					= Smooth;
				htf_UpperThreshold			= 2;
				htf_LowerThreshold			= -2;
				htf_UseStochasticsFilter	= true;
				
				TradeBeginTime 				= DateTime.Parse("08:28", System.Globalization.CultureInfo.InvariantCulture) ;
				TradeEndTime 				= DateTime.Parse("15:59", System.Globalization.CultureInfo.InvariantCulture) ;
				
				Qty1						= 1;
				Qty2						= 1;
				Qty3						= 1;
				Qty4						= 1;
				Qty5						= 1;
				
				T1 							= 10;
				T2 							= 20;
				T3 							= 30;
				T4 							= 40;
				T5 							= 50;
				Stop						= 50;
				
				TargetOffset				= 2;
				
				UseTrailStop				= true;
				TrailStopTrigger			= 25;
				
				DailyStopLimit				= 100;
				DailyTargetLimit			= 100;
				
				ShowStats					= true;
				
				//UseTrailStop 				= false;
				//UseTarget 				= true;
				//UseLimitOrder 			= false;
				
				//TradingKCPivots Defaults
				pivotRangeType		 		= PivotRangeKC.Daily;
				priorDayHlc					= HLCCalculationModeKC.CalcFromIntradayData;
				userDefinedClose			= 0;
				userDefinedHigh		 		= 0;
				userDefinedLow		 		= 0;
				width				 		= 20;
				showPivotZones				= false;
				pivotZoneWidth				= 6;
				pivotZoneOpacity			= 30;
			}
			else if (State == State.Configure)
			{
				if(htf_BarType == BarsPeriodType.HeikenAshi) AddHeikenAshi(Instrument.FullName,htf_BaseBarType,htf_Period,MarketDataType.Last);
				else AddDataSeries((BarsPeriodType)htf_BarType, htf_Period);
				
				AddChartIndicator(TradingKCExCon(BarsArray[0],Strength,Ma,MAPeriod,StochD,StochK,StochS,StochThreshold45,StochThreshold55));
				AddChartIndicator(MACD(BarsArray[0],ttf_Fast,ttf_Slow,ttf_Smooth));
				AddChartIndicator(TradingKCTrend(BarsArray[0],Ma,MAPeriod));
				AddChartIndicator(Stochastics(BarsArray[0],StochD,StochK,StochS));

				KCPivots = TradingKCPivots(BarsArray[0],pivotRangeType,priorDayHlc,userDefinedClose,userDefinedHigh,userDefinedLow,width,showPivotZones,pivotZoneWidth,pivotZoneOpacity);
				AddChartIndicator(KCPivots);
				
				ResetEOrderSettings(Long,false);
				ResetFOrderSettings(Long,false);
				ResetF2RevOrderSettings(Long,false);
				ResetP1OrderSettings(Long,false);
				
				TraceOrders = false;
			}
			else if(State == State.DataLoaded)
			 {
				
    		 }

			 Print("....... Running TEST Print VERSION - 1/3/2025 -> TJ -> STRATEGY MODE ..... ");
		}
		#endregion

		#region OnBarUpdate
		protected override void OnBarUpdate()
		{
			if(BarsInProgress != 0) return;
			if(CurrentBar < BarsRequiredToTrade) return;
			if(KCPivots.PD50R3R2[0] == 0) return;
			
			if(TradingKCExCon(Strength,Ma,MAPeriod,StochD,StochK,StochS,StochThreshold45,StochThreshold55).ExpFValue == true) 
				LastFSignalBar = CurrentBar-(int)TradingKCExCon(Strength,Ma,MAPeriod,StochD,StochK,StochS,StochThreshold45,StochThreshold55).ExpSignalBar;
			if(TradingKCExCon(Strength,Ma,MAPeriod,StochD,StochK,StochS,StochThreshold45,StochThreshold55).ExpEValue == true) 
				LastESignalBar = CurrentBar-(int)TradingKCExCon(Strength,Ma,MAPeriod,StochD,StochK,StochS,StochThreshold45,StochThreshold55).ExpSignalBar;
			
			DisplayStatus();
			SetPivotTargets();
			
			if(PositionFlat && GetInstrumentProfitLoss() >= DailyTargetLimit) return;
			if(PositionFlat && GetInstrumentProfitLoss() <= -DailyStopLimit) return;
			
			if(PositionFlat) StopMovedToBE = false;
			if(!TimeRangeOk()) return;
			
			if(!PositionFlat)
			{
				if(UseTrailStop && StopMovedToBE) CheckStochTrailStop(Close[0]);
				if(State == State.Historical && StopMovedToBE == false) CheckTrailStopTrigger(High[0]);
				return;
			}
			
			if(CheckETrade == OnOff.On)
			{
				ETradeStrategy();
			}
		
			if(CheckFTrade == OnOff.On)
			{
				FTradeStrategy();
			}
			
			if(CheckF2ReversalTrade == OnOff.On)
			{
				F2ReversalTrade();
			}
			
			if(CheckP1Trade == OnOff.On)
			{
				P1Trade();
			}
		}
			
			private void TrackWavesAndCycles()
{
    // Retrieve the current wave, cycle, and failure status
    string currentWave = TradingKCExCon(Strength, Ma, MAPeriod, StochD, StochK, StochS, StochThreshold45, StochThreshold55).ExpWave;
    bool isFailedWave = TradingKCExCon(Strength, Ma, MAPeriod, StochD, StochK, StochS, StochThreshold45, StochThreshold55).ExpFValue;
    int signalBar = (int)TradingKCExCon(Strength, Ma, MAPeriod, StochD, StochK, StochS, StochThreshold45, StochThreshold55).ExpSignalBar;

    // Ensure we have a valid wave and failure
    if (isFailedWave && !string.IsNullOrEmpty(currentWave))
    {
		// TJ 1/3/2025 - The IsNullOrEmpty might be having an issue here keep an eye on this.
		Print("....... isFailedWave is true and also ... the current wave is not a null string  ");

        int currentWaveNumber;

		// Sometimes these try parses with the 'out' can give unexpected results 
		// ... ChatGPT recommends this approach but I would recommend breaking this logic out into separate steps 
		// for example in this code it looks like we're trying to verify information regarding the parsed wave and also make sure the current wave number is greater than zero
		// but the computer will read this as is the parsed data true and also is it tru that the currentwaveNumber is greater than 1 
        if (int.TryParse(currentWave, out currentWaveNumber) && currentWaveNumber > 1)
        {
			Print("The parse was true and the current waveNumber is greater than 1...");
            int previousWaveNumber = currentWaveNumber - 1;

            // Correct call to check the previous wave
            if (TradingKCExCon(Strength, Ma, MAPeriod, StochD, StochK, StochS, StochThreshold45, StochThreshold55).ExpWave == previousWaveNumber.ToString())
            {
                Print($"Tracking Previous Wave {previousWaveNumber}");
            }
        }
	}
			
		}
		#endregion
		
		#region E1 Trade 
		private void ETradeStrategy()
		{
			if(TradingKCExCon(Strength,Ma,MAPeriod,StochD,StochK,StochS,StochThreshold45,StochThreshold55).ExpEValue == true)
{
    CancelEOrders();
    eLongCondition = eShortCondition = false;
    eSignalTrend = TradingKCExCon(Strength,Ma,MAPeriod,StochD,StochK,StochS,StochThreshold45,StochThreshold55).ExpSignalTrend;
    eSignalBar = TradingKCExCon(Strength,Ma,MAPeriod,StochD,StochK,StochS,StochThreshold45,StochThreshold55).ExpSignalBar;
    eSignalLongPrice = eSignalShortPrice = Close[(int)eSignalBar];
    eSignalBarNumber = CurrentBar-(int)eSignalBar;
    eSignalWave = TradingKCExCon(Strength,Ma,MAPeriod,StochD,StochK,StochS,StochThreshold45,StochThreshold55).ExpWave;
}

if(TradeLong && eSignalTrend == 1)
{
    eLongCondition = true;

    //HTF Indicators and Filters
	if (UseHTF && TradingKCTrend(BarsArray[1], Ma, MAPeriod).Trend[0] != 1) eLongCondition = false;
    if (UseHTF && htf_UseMacdFilter && MACD(BarsArray[1], htf_Fast, htf_Slow, htf_Smooth)[0] <= 0) eLongCondition = false;
    if (UseHTF && htf_UseMacdFilter && MACD(BarsArray[1], htf_Fast, htf_Slow, htf_Smooth).Avg[0] <= 0) eLongCondition = false;
	if (UseHTF && htf_UseMacdFilter && MACD(BarsArray[1], htf_Fast, htf_Slow, htf_Smooth).Avg[0] >= htf_UpperThreshold) eLongCondition = false;

    //TTF Indicators and Filters
	if (TradingKCExCon(Strength,Ma,MAPeriod,StochD,StochK,StochS,StochThreshold45,StochThreshold55).GetCycleActive() == true)  eLongCondition = false;
    if (TradingKCTrend(BarsArray[0], Ma, MAPeriod).Trend[0] != 1) eLongCondition = false;
    if (MACD(BarsArray[0], ttf_Fast, ttf_Slow, ttf_Smooth).Avg[0] < 0) eLongCondition = false;
	//if (MACD(BarsArray[0], ttf_Fast, ttf_Slow, ttf_Smooth)[0] < 0) eLongCondition = false;
	if (MACD(BarsArray[0], ttf_Fast, ttf_Slow, ttf_Smooth).Avg[0] >= ttf_UpperThreshold) eLongCondition = false;
	if (MACD(BarsArray[0], ttf_Fast, ttf_Slow, ttf_Smooth)[0] <= MACD(BarsArray[0], ttf_Fast, ttf_Slow, ttf_Smooth)[1]) eLongCondition = false;
    //if (Stochastics(StochD, StochK, StochS).K[1] > StochThreshold45) eLongCondition = false;
    if (Close[0] <= Open[1]) eLongCondition = false;
    
    if(eLongCondition == false) CancelEOrders();
}


if(TradeShort && eSignalTrend == -1)
{
    eShortCondition = true;

    //HTF Indicators and Filters
	if (UseHTF && TradingKCTrend(BarsArray[1], Ma, MAPeriod).Trend[0] != -1) eShortCondition = false;
    if (UseHTF && htf_UseMacdFilter && MACD(BarsArray[1], htf_Fast, htf_Slow, htf_Smooth)[0] >= 0) eShortCondition = false;
    if (UseHTF && htf_UseMacdFilter && MACD(BarsArray[1], htf_Fast, htf_Slow, htf_Smooth).Avg[0] >= 0) eShortCondition = false;
	if (UseHTF && htf_UseMacdFilter && MACD(BarsArray[1], htf_Fast, htf_Slow, htf_Smooth).Avg[0] <= htf_LowerThreshold) eShortCondition = false;

    //TTF Indicators and Filters
	if (TradingKCExCon(Strength,Ma,MAPeriod,StochD,StochK,StochS,StochThreshold45,StochThreshold55).GetCycleActive() == true)  eShortCondition = false;
    if (TradingKCTrend(BarsArray[0], Ma, MAPeriod).Trend[0] != -1) eShortCondition = false;
    if (MACD(BarsArray[0], ttf_Fast, ttf_Slow, ttf_Smooth).Avg[0] > 0) eShortCondition = false;
	//if (MACD(BarsArray[0], ttf_Fast, ttf_Slow, ttf_Smooth)[0] > 0) eShortCondition = false;
	if (MACD(BarsArray[0], ttf_Fast, ttf_Slow, ttf_Smooth).Avg[0] <= ttf_LowerThreshold) eShortCondition = false;
	if (MACD(BarsArray[0], ttf_Fast, ttf_Slow, ttf_Smooth)[0] >= MACD(BarsArray[0], ttf_Fast, ttf_Slow, ttf_Smooth)[1]) eShortCondition = false;
    //if (Stochastics(StochD, StochK, StochS).K[1] < StochThreshold55) eShortCondition = false;
    if (Close[0] >= Open[1]) eShortCondition = false;
	
    if(eShortCondition == false) CancelEOrders();
}

			if(eLongCondition && PositionFlat)	
			{
				ResetEOrderSettings(Long,false);
				if(Qty1 > 0) EOrder1 = EnterLong(Qty1,"E Long1");	
				if(Qty2 > 0) EOrder2 = EnterLong(Qty2,"E Long2");
				if(Qty3 > 0) EOrder3 = EnterLong(Qty3,"E Long3");
				if(Qty4 > 0) EOrder4 = EnterLong(Qty4,"E Long4");
				if(Qty5 > 0) EOrder5 = EnterLong(Qty5,"E Long5");
				eLongCondition = false;
				
				Print($"[ETrade Long Entry] Instrument: {Instrument.FullName}");
    Print($"[ETrade Long Entry] Time: {Time[0]}, eLongCondition: {eLongCondition}, PositionFlat: {PositionFlat}");
    Print($"[ETrade Long Entry] HTF Trend (BarsArray[1]): {TradingKCTrend(BarsArray[1], Ma, MAPeriod).Trend[0]}");
    Print($"[ETrade Long Entry] HTF MACD (Fast): {MACD(BarsArray[1], htf_Fast, htf_Slow, htf_Smooth)[0]}");
    Print($"[ETrade Long Entry] HTF MACD (Avg): {MACD(BarsArray[1], htf_Fast, htf_Slow, htf_Smooth).Avg[0]}, UpperThreshold: {htf_UpperThreshold}");
    Print($"[ETrade Long Entry] TTF Cycle Active: {TradingKCExCon(Strength, Ma, MAPeriod, StochD, StochK, StochS, StochThreshold45, StochThreshold55).GetCycleActive()}");
    Print($"[ETrade Long Entry] TTF Trend (BarsArray[0]): {TradingKCTrend(BarsArray[0], Ma, MAPeriod).Trend[0]}");
    Print($"[ETrade Long Entry] TTF MACD (Avg): {MACD(BarsArray[0], ttf_Fast, ttf_Slow, ttf_Smooth).Avg[0]}, UpperThreshold: {ttf_UpperThreshold}");
    Print($"[ETrade Long Entry] TTF MACD Current <= Previous: {MACD(BarsArray[0], ttf_Fast, ttf_Slow, ttf_Smooth)[0]} <= {MACD(BarsArray[0], ttf_Fast, ttf_Slow, ttf_Smooth)[1]}");
    Print($"[ETrade Long Entry] Current Close: {Close[0]}, Previous Open: {Open[1]}");

			}
			if(eShortCondition && PositionFlat)
			{
				ResetEOrderSettings(Short,false);
				if(Qty1 > 0) EOrder1 = EnterShort(Qty1,"E Short1");	
				if(Qty2 > 0) EOrder2 = EnterShort(Qty2,"E Short2");
				if(Qty3 > 0) EOrder3 = EnterShort(Qty3,"E Short3");
				if(Qty4 > 0) EOrder4 = EnterShort(Qty4,"E Short4");
				if(Qty5 > 0) EOrder5 = EnterShort(Qty5,"E Short5");
				eShortCondition = false;
				
				Print($"[ETrade Short Entry] Instrument: {Instrument.FullName}");
    Print($"[ETrade Short Entry] Time: {Time[0]}, eShortCondition: {eShortCondition}, PositionFlat: {PositionFlat}");
    Print($"[ETrade Short Entry] HTF Trend (BarsArray[1]): {TradingKCTrend(BarsArray[1], Ma, MAPeriod).Trend[0]}");
    Print($"[ETrade Short Entry] HTF MACD (Fast): {MACD(BarsArray[1], htf_Fast, htf_Slow, htf_Smooth)[0]}");
    Print($"[ETrade Short Entry] HTF MACD (Avg): {MACD(BarsArray[1], htf_Fast, htf_Slow, htf_Smooth).Avg[0]}, LowerThreshold: {htf_LowerThreshold}");
    Print($"[ETrade Short Entry] TTF Cycle Active: {TradingKCExCon(Strength, Ma, MAPeriod, StochD, StochK, StochS, StochThreshold45, StochThreshold55).GetCycleActive()}");
    Print($"[ETrade Short Entry] TTF Trend (BarsArray[0]): {TradingKCTrend(BarsArray[0], Ma, MAPeriod).Trend[0]}");
    Print($"[ETrade Short Entry] TTF MACD (Avg): {MACD(BarsArray[0], ttf_Fast, ttf_Slow, ttf_Smooth).Avg[0]}, LowerThreshold: {ttf_LowerThreshold}");
    Print($"[ETrade Short Entry] TTF MACD Current >= Previous: {MACD(BarsArray[0], ttf_Fast, ttf_Slow, ttf_Smooth)[0]} >= {MACD(BarsArray[0], ttf_Fast, ttf_Slow, ttf_Smooth)[1]}");
    Print($"[ETrade Short Entry] Current Close: {Close[0]}, Previous Open: {Open[1]}");

			}
		}
		#endregion

		#region F1-Trade
		private void FTradeStrategy()
		{
			// Cancel order if a Wave is Active
			if(TradingKCExCon(Strength,Ma,MAPeriod,StochD,StochK,StochS,StochThreshold45,StochThreshold55).isWaveActive)
			{
				fLongCondition = fShortCondition = false;
				CancelFOrders();
				fSignalTrend = 0;
				return;
			} 
			
			if(TradingKCExCon(Strength,Ma,MAPeriod,StochD,StochK,StochS,StochThreshold45,StochThreshold55).ExpFValue == true)
			{
				CancelFOrders();
				fLongCondition = fShortCondition = false;
				fSignalTrend = TradingKCExCon(Strength,Ma,MAPeriod,StochD,StochK,StochS,StochThreshold45,StochThreshold55).ExpSignalTrend;
				fSignalBar = TradingKCExCon(Strength,Ma,MAPeriod,StochD,StochK,StochS,StochThreshold45,StochThreshold55).ExpSignalBar;
				fSignalLongPrice = High[(int)fSignalBar];
				fSignalShortPrice = Low[(int)fSignalBar];
				fSignalBarNumber = CurrentBar-(int)fSignalBar;
			} 
						
			if (TradeLong && fSignalTrend == 1)

			{
				fLongCondition = true;
				
				//HTF Conditions
				if (UseHTF && TradingKCTrend(BarsArray[1], Ma, MAPeriod).Trend[0] != 1) fLongCondition = false;
				if (UseHTF && htf_UseMacdFilter && MACD(BarsArray[1], htf_Fast, htf_Slow, htf_Smooth)[0] <= 0) fLongCondition = false;
				if (UseHTF && htf_UseMacdFilter && MACD(BarsArray[1], htf_Fast, htf_Slow, htf_Smooth).Avg[0] <= 0) fLongCondition = false;
				
				//TTF Conditions
				if (TradingKCTrend(Ma,MAPeriod).Trend[0] != 1) fLongCondition = false;
				if (TradingKCExCon(Strength,Ma,MAPeriod,StochD,StochK,StochS,StochThreshold45,StochThreshold55).GetWaveActive() == true)  fLongCondition = false;
				if (MACD(BarsArray[0], ttf_Fast, ttf_Slow, ttf_Smooth)[0] <= MACD(BarsArray[0], ttf_Fast, ttf_Slow, ttf_Smooth).Avg[0]) fLongCondition = false;
				//if (MACD(BarsArray[0], ttf_Fast, ttf_Slow, ttf_Smooth)[0] <= 0) fLongCondition = false;
				if (Close[0] <= Close[1]) fLongCondition = false;
				
				if(fLongCondition == false) CancelFOrders();
			}
			
			if (TradeShort && fSignalTrend == -1)

			{
				fShortCondition = true;
				
				//HTF Conditions
				if (UseHTF && TradingKCTrend(BarsArray[1], Ma, MAPeriod).Trend[0] != 1) fLongCondition = false;
				if (UseHTF && htf_UseMacdFilter && MACD(BarsArray[1], htf_Fast, htf_Slow, htf_Smooth)[0] <= 0) fLongCondition = false;
				if (UseHTF && htf_UseMacdFilter && MACD(BarsArray[1], htf_Fast, htf_Slow, htf_Smooth).Avg[0] <= 0) fLongCondition = false;
				
				//TTF Conditions
				if(TradingKCTrend(Ma,MAPeriod).Trend[0] != -1) fShortCondition = false;
				if (TradingKCExCon(Strength,Ma,MAPeriod,StochD,StochK,StochS,StochThreshold45,StochThreshold55).GetWaveActive() == true)  fShortCondition = false;
				if (MACD(BarsArray[0], ttf_Fast, ttf_Slow, ttf_Smooth)[0] >= MACD(BarsArray[0], ttf_Fast, ttf_Slow, ttf_Smooth).Avg[0]) fShortCondition = false;
				//if (MACD(BarsArray[0], ttf_Fast, ttf_Slow, ttf_Smooth)[0] >= 0) fShortCondition = false;
				if (Close[0] >= Close[1]) fShortCondition = false;
				
				if(fShortCondition == false) CancelFOrders();
			}
			
			if(fLongCondition && PositionFlat)
			{
				ResetFOrderSettings(Long,false);
				if(GetCurrentBid() < fSignalLongPrice)
				{
					if(Qty1 > 0) FOrder1 = EnterLong(Qty1,"F Long1");	
					if(Qty2 > 0) FOrder2 = EnterLong(Qty2,"F Long2");
					if(Qty3 > 0) FOrder3 = EnterLong(Qty3,"F Long3");
					if(Qty4 > 0) FOrder4 = EnterLong(Qty4,"F Long4");
					if(Qty5 > 0) FOrder5 = EnterLong(Qty5,"F Long5");
					fLongCondition = false;
				}
			}
			
			if(fShortCondition && PositionFlat)
			{
				ResetFOrderSettings(Short,false);
				if(GetCurrentAsk() > fSignalShortPrice)
				{
					if(Qty1 > 0) FOrder1 = EnterShort(Qty1,"F Short1");	
					if(Qty2 > 0) FOrder2 = EnterShort(Qty2,"F Short2");
					if(Qty3 > 0) FOrder3 = EnterShort(Qty3,"F Short3");
					if(Qty4 > 0) FOrder4 = EnterShort(Qty4,"F Short4");
					if(Qty5 > 0) FOrder5 = EnterShort(Qty5,"F Short5");
					fShortCondition = false;
				}
			}
		}
		#endregion

		#region F2 Trade
		private void F2ReversalTrade()
		{
			if(TradingKCExCon(Strength,Ma,MAPeriod,StochD,StochK,StochS,StochThreshold45,StochThreshold55).ExpFValue == true)
			{
				CancelF2RevOrders();
				f2RevLongCondition = f2RevShortCondition = false;
				f2RevSignalTrend = TradingKCExCon(Strength,Ma,MAPeriod,StochD,StochK,StochS,StochThreshold45,StochThreshold55).ExpSignalTrend;
				f2RevSignalBar = TradingKCExCon(Strength,Ma,MAPeriod,StochD,StochK,StochS,StochThreshold45,StochThreshold55).ExpSignalBar;
				f2RevSignalLongPrice = High[(int)f2RevSignalBar];
				f2RevSignalShortPrice = Low[(int)f2RevSignalBar];
				f2RevSignalBarNumber = CurrentBar-(int)f2RevSignalBar;
			}
					
			if(TradeLong && f2RevSignalTrend == -1)
			{
				f2RevLongCondition = true;
				if(TradingKCTrend(Ma,MAPeriod).Trend[0] != -1) f2RevLongCondition = false;
				
				
				if(f2RevLongCondition == false) CancelF2RevOrders();
			}
			
			if(TradeShort && f2RevSignalTrend == 1)
			{
				f2RevShortCondition = true;
				if(TradingKCTrend(Ma,MAPeriod).Trend[0] != 1) f2RevShortCondition = false;
				
				
				if(f2RevShortCondition == false) CancelF2RevOrders();
			}
						
			if(f2RevLongCondition)
			{
				ResetF2RevOrderSettings(Long,false);
				if(GetCurrentBid() < f2RevSignalLongPrice)
				{
					if(Qty1 > 0) F2RevOrder1 = EnterLongStopMarket(0,true,Qty1,f2RevSignalLongPrice,"F2Rev Long1");	
					if(Qty2 > 0) F2RevOrder2 = EnterLongStopMarket(0,true,Qty2,f2RevSignalLongPrice,"F2Rev Long2");
					if(Qty3 > 0) F2RevOrder3 = EnterLongStopMarket(0,true,Qty3,f2RevSignalLongPrice,"F2Rev Long3");
					if(Qty4 > 0) F2RevOrder4 = EnterLongStopMarket(0,true,Qty4,f2RevSignalLongPrice,"F2Rev Long4");
					if(Qty5 > 0) F2RevOrder5 = EnterLongStopMarket(0,true,Qty5,f2RevSignalLongPrice,"F2Rev Long5");
					f2RevLongCondition = false;
				}
			}
			
			if(f2RevShortCondition)
			{
				ResetF2RevOrderSettings(Short,false);
				if(GetCurrentAsk() > f2RevSignalShortPrice)
				{
					if(Qty1 > 0) F2RevOrder1 = EnterShortStopMarket(0,true,Qty1,f2RevSignalShortPrice,"F2Rev Short1");	
					if(Qty2 > 0) F2RevOrder2 = EnterShortStopMarket(0,true,Qty2,f2RevSignalShortPrice,"F2Rev Short2");
					if(Qty3 > 0) F2RevOrder3 = EnterShortStopMarket(0,true,Qty3,f2RevSignalShortPrice,"F2Rev Short3");
					if(Qty4 > 0) F2RevOrder4 = EnterShortStopMarket(0,true,Qty4,f2RevSignalShortPrice,"F2Rev Short4");
					if(Qty5 > 0) F2RevOrder5 = EnterShortStopMarket(0,true,Qty5,f2RevSignalShortPrice,"F2Rev Short5");
					f2RevShortCondition = false;
				}
			}
		}
		#endregion
		
		#region P1 Trade
		private void P1Trade()
		{
	/* This setup uses the PD50% pivots, the CD50% pivots and the PD Pivots to enter based on MACD conditions on both time frames. It does not use the ExCon, it is purely 
	a momentum trade on pivot points*/
			
   if (TradeLong)
{
    p1LongCondition = true;
    p1SignalLongPrice = 0; // Reset entry price

    // Assign pivot to long signal price
    if (High[0] >= KCPivots.PD50R3R2[0]) p1SignalLongPrice = KCPivots.PD50R3R2[0];
    if (High[0] >= KCPivots.PD50R2R1[0]) p1SignalLongPrice = KCPivots.PD50R2R1[0];
    if (High[0] >= KCPivots.PD50R1PP[0]) p1SignalLongPrice = KCPivots.PD50R1PP[0];
    if (High[0] >= KCPivots.PD50PPS1[0]) p1SignalLongPrice = KCPivots.PD50PPS1[0];
    if (High[0] >= KCPivots.PD50S1S2[0]) p1SignalLongPrice = KCPivots.PD50S1S2[0];
    if (High[0] >= KCPivots.PD50S2S3[0]) p1SignalLongPrice = KCPivots.PD50S2S3[0];

    // Track the signal bar if a valid signal is generated
    if (p1SignalLongPrice > 0 && p1SignalBar == 0)
    {
        p1SignalBar = CurrentBar; // Set the signal bar index
        p1SignalBarNumber = 0; // Reset bar number when the signal is generated
    }

    // Update signal bar number
    if (p1SignalBar > 0)
    {
        p1SignalBarNumber = CurrentBar - (int)p1SignalBar;
    }

    // Validate that conditions are met on the signal bar
    if (p1SignalBarNumber > 0) p1LongCondition = false; // Invalidate if conditions are met late

    // HTF Long Conditions
    if (UseHTF && htf_UseMacdFilter && MACD(BarsArray[1], htf_Fast, htf_Slow, htf_Smooth)[0] <= htf_UpperThreshold) 
		p1LongCondition = false;
	
	if (UseHTF && htf_UseMacdFilter && MACD(BarsArray[1], htf_Fast, htf_Slow, htf_Smooth).Avg[0] >= htf_UpperThreshold) 
		p1LongCondition = false;

    // TTF Long Conditions
    if (MACD(BarsArray[0], ttf_Fast, ttf_Slow, ttf_Smooth)[0] <= ttf_UpperThreshold) 
		p1LongCondition = false;

    if (Close[0] <= Open[1]) p1LongCondition = false;

    // Cancel orders if invalidated
    if (!p1LongCondition)
    {
        CancelP1Orders();
        p1SignalBar = 0; // Reset signal tracking
        p1SignalBarNumber = 0;
    }

    // Execute Long Trades with 5 positions
    if (p1LongCondition && PositionFlat && p1SignalLongPrice > 0)
    {
        ResetP1OrderSettings(Long, false);
        if (Qty1 > 0) P1Order1 = EnterLong(Qty1, "P1 Long1");
        if (Qty2 > 0) P1Order2 = EnterLong(Qty2, "P1 Long2");
        if (Qty3 > 0) P1Order3 = EnterLong(Qty3, "P1 Long3");
        if (Qty4 > 0) P1Order4 = EnterLong(Qty4, "P1 Long4");
        if (Qty5 > 0) P1Order5 = EnterLong(Qty5, "P1 Long5");
    }
}


   if (TradeShort)
{
    p1ShortCondition = true;
    p1SignalShortPrice = 0; // Reset entry price

    // Assign pivot to short signal price
    if (Low[0] <= KCPivots.PD50R3R2[0]) p1SignalShortPrice = KCPivots.PD50R3R2[0];
    if (Low[0] <= KCPivots.PD50R2R1[0]) p1SignalShortPrice = KCPivots.PD50R2R1[0];
    if (Low[0] <= KCPivots.PD50R1PP[0]) p1SignalShortPrice = KCPivots.PD50R1PP[0];
    if (Low[0] <= KCPivots.PD50PPS1[0]) p1SignalShortPrice = KCPivots.PD50PPS1[0];
    if (Low[0] <= KCPivots.PD50S1S2[0]) p1SignalShortPrice = KCPivots.PD50S1S2[0];
    if (Low[0] <= KCPivots.PD50S2S3[0]) p1SignalShortPrice = KCPivots.PD50S2S3[0];

    // HTF Short Conditions
    if (UseHTF && htf_UseMacdFilter && MACD(BarsArray[1], htf_Fast, htf_Slow, htf_Smooth)[0] >= htf_LowerThreshold)
        p1ShortCondition = false;
	
	if (UseHTF && htf_UseMacdFilter && MACD(BarsArray[1], htf_Fast, htf_Slow, htf_Smooth).Avg[0] <= htf_LowerThreshold)
        p1ShortCondition = false;

    // TTF Short Conditions
    if (MACD(BarsArray[0], ttf_Fast, ttf_Slow, ttf_Smooth)[0] >= ttf_LowerThreshold) 
        p1ShortCondition = false;
    if (Close[0] >= Open[1]) 
        p1ShortCondition = false;

    // Validate signal bar and ensure conditions align on the same bar
    if (p1SignalBar != CurrentBar && p1SignalBarNumber > 0) 
        p1ShortCondition = false;

    // Cancel orders if invalidated
    if (!p1ShortCondition)
        CancelP1Orders();

    // Execute Short Trades with 5 positions
    if (p1ShortCondition && PositionFlat && p1SignalShortPrice > 0)

    {
        ResetP1OrderSettings(Short, false);
        if (Qty1 > 0) P1Order1 = EnterShort(Qty1, "P1 Short1");
        if (Qty2 > 0) P1Order2 = EnterShort(Qty2, "P1 Short2");
        if (Qty3 > 0) P1Order3 = EnterShort(Qty3, "P1 Short3");
        if (Qty4 > 0) P1Order4 = EnterShort(Qty4, "P1 Short4");
        if (Qty5 > 0) P1Order5 = EnterShort(Qty5, "P1 Short5");
			
			//Debugging and Prints
			Print($"{Time[0]} - Assigned Long Signal Price: {p1SignalLongPrice}");
			Print($"{Time[0]} - Assigned Short Signal Price: {p1SignalShortPrice}");
			Print($"{Time[0]} - LongCondition: {p1LongCondition}, HTF MACD: {MACD(BarsArray[1], htf_Fast, htf_Slow, htf_Smooth)[0]}, TTF MACD: {MACD(BarsArray[0], ttf_Fast, ttf_Slow, ttf_Smooth)[0]}, Close: {Close[0]}, Open[1]: {Open[1]}");
			Print($"{Time[0]} - ShortCondition: {p1ShortCondition}, HTF MACD: {MACD(BarsArray[1], htf_Fast, htf_Slow, htf_Smooth)[0]}, TTF MACD: {MACD(BarsArray[0], ttf_Fast, ttf_Slow, ttf_Smooth)[0]}, Close: {Close[0]}, Open[1]: {Open[1]}");
			Print($"{Time[0]} - Entering Long Trade at {p1SignalLongPrice} with Qty1: {Qty1}, Qty2: {Qty2}, Qty3: {Qty3}, Qty4: {Qty4}, Qty5: {Qty5}");
			Print($"{Time[0]} - Entering Short Trade at {p1SignalShortPrice} with Qty1: {Qty1}, Qty2: {Qty2}, Qty3: {Qty3}, Qty4: {Qty4}, Qty5: {Qty5}");
			if (!p1LongCondition)
    			Print($"{Time[0]} - Canceling Long Orders: P1LongCondition invalidated");
			if (!p1ShortCondition)
    			Print($"{Time[0]} - Canceling Short Orders: P1ShortCondition invalidated");

        }
    }
}
#endregion 

		#region HTF MACD Filter for F2Rev
		private bool htf_F2RevMACD(int Direction)
		{
			if(UseHTF == false) return true;
			if(htf_UseMacdFilter == false) return true;
			
			if(Direction > 0)
			{
				if(MACD(BarsArray[1],htf_Fast,htf_Slow,htf_Smooth)[0] < htf_LowerThreshold) return true;
				else return false;
			}
			else
			{
				if(MACD(BarsArray[1],htf_Fast,htf_Slow,htf_Smooth)[0] > htf_UpperThreshold) return true;
				else return false;
			}
		}
		#endregion
		
		#region TTF MACD Filter
		private bool ttf_MACD(int Direction)
		{
			if(ttf_UseMacdFilter == false) return true;

			if(Direction > 0)
			{
				if(MACD(BarsArray[0],ttf_Fast,ttf_Slow,ttf_Smooth)[0] > ttf_UpperThreshold) return false;
				else return true;
			}
			else
			{
				if(MACD(BarsArray[0],ttf_Fast,ttf_Slow,ttf_Smooth)[0] < ttf_LowerThreshold) return false;
				else return true;
			}
		}
		#endregion
		
		#region HTF Trend Filter
		private bool htf_Trend(int Direction)
		{
			if(UseHTF == false) return true;
			if(htf_UseTrendFilter == false) return true;
			
			if(Direction > 0)
			{
				if(TradingKCTrend(BarsArray[1],Ma,MAPeriod).Trend[0] > 0) return true;
				else return false;
			}
			else
			{
				if(TradingKCTrend(BarsArray[1],Ma,MAPeriod).Trend[0] < 0) return true;
				else return false;
			}
		}
		#endregion
		
		#region HTF MACD Filter
		
		private bool htf_MACD(int Direction)
		{
    		if(UseHTF == false) return true;
    		if(htf_UseMacdFilter == false) return true;
    
    		if(Direction > 0)
    		{
        		if(MACD(BarsArray[1], htf_Fast, htf_Slow, htf_Smooth)[0] > 0) return true;
        		else return false;
    		}
    		else
    		{
        		if(MACD(BarsArray[1], htf_Fast, htf_Slow, htf_Smooth)[0] < 0) return true;
        		else return false;
    		}
		}
		#endregion
		
		#region HTF Stochastics Filter

		private bool htf_StochasticsFilter()
		{
    		// Skip the filter if HTF or HTF Stochastics filter is not enabled
    		if (!UseHTF && !htf_UseStochasticsFilter)
        		return true;

    		// Access Stochastics on the higher timeframe
    		double htf_K = Stochastics(BarsArray[1], StochD, StochK, StochS).K[1]; // Get %K value
    		double htf_D = Stochastics(BarsArray[1], StochD, StochK, StochS).D[1]; // Get %D value

    		// Return true to indicate the filter passed (logic for thresholds handled elsewhere)
    		return true;
		}

#endregion

		#region BE & TrailStop
		private void CheckTrailStopTrigger(double lastPrice)
		{
			bool UseSSO = false;
			
			if(UseTrailStop == false) return;
			
			if(PositionLong)
			{
				if(lastPrice >= (Position.AveragePrice+(TrailStopTrigger*TickSize)))
				{
					StopMovedToBE = true;
					BESignalBar = CurrentBar;
					Above50 = Below50 = false;
					SetStopLoss("E Long1",CalculationMode.Price,Position.AveragePrice,UseSSO);
					SetStopLoss("E Long2",CalculationMode.Price,Position.AveragePrice,UseSSO);
					SetStopLoss("E Long3",CalculationMode.Price,Position.AveragePrice,UseSSO);
					SetStopLoss("E Long4",CalculationMode.Price,Position.AveragePrice,UseSSO);
					SetStopLoss("E Long5",CalculationMode.Price,Position.AveragePrice,UseSSO);
					
					SetStopLoss("F Long1",CalculationMode.Price,Position.AveragePrice,UseSSO);
					SetStopLoss("F Long2",CalculationMode.Price,Position.AveragePrice,UseSSO);
					SetStopLoss("F Long3",CalculationMode.Price,Position.AveragePrice,UseSSO);
					SetStopLoss("F Long4",CalculationMode.Price,Position.AveragePrice,UseSSO);
					SetStopLoss("F Long5",CalculationMode.Price,Position.AveragePrice,UseSSO);
					
					SetStopLoss("F2Rev Long1",CalculationMode.Price,Position.AveragePrice,UseSSO);
					SetStopLoss("F2Rev Long2",CalculationMode.Price,Position.AveragePrice,UseSSO);
					SetStopLoss("F2Rev Long3",CalculationMode.Price,Position.AveragePrice,UseSSO);
					SetStopLoss("F2Rev Long4",CalculationMode.Price,Position.AveragePrice,UseSSO);
					SetStopLoss("F2Rev Long5",CalculationMode.Price,Position.AveragePrice,UseSSO);
					
					SetStopLoss("P1 Long1",CalculationMode.Price,Position.AveragePrice,UseSSO);
					SetStopLoss("P1 Long2",CalculationMode.Price,Position.AveragePrice,UseSSO);
					SetStopLoss("P1 Long3",CalculationMode.Price,Position.AveragePrice,UseSSO);
					SetStopLoss("P1 Long4",CalculationMode.Price,Position.AveragePrice,UseSSO);
					SetStopLoss("P1 Long5",CalculationMode.Price,Position.AveragePrice,UseSSO);
				}
			}
			
			if(PositionShort)
			{
				if(lastPrice <= (Position.AveragePrice-(TrailStopTrigger*TickSize)))
				{
					StopMovedToBE = true;
					BESignalBar = CurrentBar;
					Above50 = Below50 = false;
					SetStopLoss("E Short1",CalculationMode.Price,Position.AveragePrice,UseSSO);
					SetStopLoss("E Short2",CalculationMode.Price,Position.AveragePrice,UseSSO);
					SetStopLoss("E Short3",CalculationMode.Price,Position.AveragePrice,UseSSO);
					SetStopLoss("E Short4",CalculationMode.Price,Position.AveragePrice,UseSSO);
					SetStopLoss("E Short5",CalculationMode.Price,Position.AveragePrice,UseSSO);
					
					SetStopLoss("F Short1",CalculationMode.Price,Position.AveragePrice,UseSSO);
					SetStopLoss("F Short2",CalculationMode.Price,Position.AveragePrice,UseSSO);
					SetStopLoss("F Short3",CalculationMode.Price,Position.AveragePrice,UseSSO);
					SetStopLoss("F Short4",CalculationMode.Price,Position.AveragePrice,UseSSO);
					SetStopLoss("F Short5",CalculationMode.Price,Position.AveragePrice,UseSSO);
					
					SetStopLoss("F2Rev Short1",CalculationMode.Price,Position.AveragePrice,UseSSO);
					SetStopLoss("F2Rev Short2",CalculationMode.Price,Position.AveragePrice,UseSSO);
					SetStopLoss("F2Rev Short3",CalculationMode.Price,Position.AveragePrice,UseSSO);
					SetStopLoss("F2Rev Short4",CalculationMode.Price,Position.AveragePrice,UseSSO);
					SetStopLoss("F2Rev Short5",CalculationMode.Price,Position.AveragePrice,UseSSO);
					
					SetStopLoss("P1 Short1",CalculationMode.Price,Position.AveragePrice,UseSSO);
					SetStopLoss("P1 Short2",CalculationMode.Price,Position.AveragePrice,UseSSO);
					SetStopLoss("P1 Short3",CalculationMode.Price,Position.AveragePrice,UseSSO);
					SetStopLoss("P1 Short4",CalculationMode.Price,Position.AveragePrice,UseSSO);
					SetStopLoss("P1 Short5",CalculationMode.Price,Position.AveragePrice,UseSSO);
				}
			}
		}
		
		private void CheckStochTrailStop(double lastPrice)
		{
			bool UseSSO = false;
			
			if(PositionLong)
			{
				if(Stochastics(StochD,StochK,StochS).K[0] > 50 && Below50 == false)
				{
					lowestLow = Low[0];
					BESignalBar++;
					return;
				}
				for(int i = (CurrentBar-BESignalBar); i >= 0; i--)
				{
					if(Stochastics(StochD,StochK,StochS).K[i] < 50)
					{
						Below50 = true;
						lowestLow = Math.Min(lowestLow,Low[i]);
					}
					if(Below50 && Stochastics(StochD,StochK,StochS).K[0] > 50)
					{
						SetStopLoss("E Long1",CalculationMode.Price,lowestLow,UseSSO);
						SetStopLoss("E Long2",CalculationMode.Price,lowestLow,UseSSO);
						SetStopLoss("E Long3",CalculationMode.Price,lowestLow,UseSSO);
						SetStopLoss("E Long4",CalculationMode.Price,lowestLow,UseSSO);
						SetStopLoss("E Long5",CalculationMode.Price,lowestLow,UseSSO);
						
						SetStopLoss("F Long1",CalculationMode.Price,lowestLow,UseSSO);
						SetStopLoss("F Long2",CalculationMode.Price,lowestLow,UseSSO);
						SetStopLoss("F Long3",CalculationMode.Price,lowestLow,UseSSO);
						SetStopLoss("F Long4",CalculationMode.Price,lowestLow,UseSSO);
						SetStopLoss("F Long5",CalculationMode.Price,lowestLow,UseSSO);
						
						SetStopLoss("F2Rev Long1",CalculationMode.Price,lowestLow,UseSSO);
						SetStopLoss("F2Rev Long2",CalculationMode.Price,lowestLow,UseSSO);
						SetStopLoss("F2Rev Long3",CalculationMode.Price,lowestLow,UseSSO);
						SetStopLoss("F2Rev Long4",CalculationMode.Price,lowestLow,UseSSO);
						SetStopLoss("F2Rev Long5",CalculationMode.Price,lowestLow,UseSSO);
						
						SetStopLoss("P1 Long1",CalculationMode.Price,lowestLow,UseSSO);
						SetStopLoss("P1 Long2",CalculationMode.Price,lowestLow,UseSSO);
						SetStopLoss("P1 Long3",CalculationMode.Price,lowestLow,UseSSO);
						SetStopLoss("P1 Long4",CalculationMode.Price,lowestLow,UseSSO);
						SetStopLoss("P1 Long5",CalculationMode.Price,lowestLow,UseSSO);
						BESignalBar = CurrentBar;
						Below50 = false;
					}
				}
				
				if(TrailAllPositions)
				{
					double origStop = Position.AveragePrice-(Stop*TickSize);
					double newAllTargetsPrice = Math.Max(allTargetsPrice + (lowestLow-origStop),lastAllTargetsPrice);
					SetProfitTarget("E Long2",CalculationMode.Price,newAllTargetsPrice);
					SetProfitTarget("E Long3",CalculationMode.Price,newAllTargetsPrice);
					SetProfitTarget("E Long4",CalculationMode.Price,newAllTargetsPrice);
					SetProfitTarget("E Long5",CalculationMode.Price,newAllTargetsPrice);
					
					SetProfitTarget("F Long2",CalculationMode.Price,newAllTargetsPrice);
					SetProfitTarget("F Long3",CalculationMode.Price,newAllTargetsPrice);
					SetProfitTarget("F Long4",CalculationMode.Price,newAllTargetsPrice);
					SetProfitTarget("F Long5",CalculationMode.Price,newAllTargetsPrice);
					
					SetProfitTarget("F2Rev Long2",CalculationMode.Price,newAllTargetsPrice);
					SetProfitTarget("F2Rev Long3",CalculationMode.Price,newAllTargetsPrice);
					SetProfitTarget("F2Rev Long4",CalculationMode.Price,newAllTargetsPrice);
					SetProfitTarget("F2Rev Long5",CalculationMode.Price,newAllTargetsPrice);
					
					SetProfitTarget("P1 Long2",CalculationMode.Price,newAllTargetsPrice);
					SetProfitTarget("P1 Long3",CalculationMode.Price,newAllTargetsPrice);
					SetProfitTarget("P1 Long4",CalculationMode.Price,newAllTargetsPrice);
					SetProfitTarget("P1 Long5",CalculationMode.Price,newAllTargetsPrice);
					
					
					lastAllTargetsPrice = newAllTargetsPrice;
				}
				else if(TrailPosition5)
				{
					double origStop = Position.AveragePrice-(Stop*TickSize);
					double newT5price = Math.Max(T5price + (lowestLow-origStop),lastT5price);
					SetProfitTarget("E Long5",CalculationMode.Price,newT5price);
					SetProfitTarget("F Long5",CalculationMode.Price,newT5price);
					SetProfitTarget("F2Rev Long5",CalculationMode.Price,newT5price);
					SetProfitTarget("P1 Long5",CalculationMode.Price,newT5price);
					lastT5price = newT5price;
				}
			}
			
			if(PositionShort)
			{
				if(Stochastics(StochD,StochK,StochS).K[0] < 50 && Above50 == false)
				{
					highestHigh = High[0];
					BESignalBar++;
					return;
				}
				for(int i = (CurrentBar-BESignalBar); i >= 0; i--)
				{
					if(Stochastics(StochD,StochK,StochS).K[i] > 50)
					{
						Above50 = true;
						highestHigh = Math.Max(highestHigh,High[i]);
					}
					if(Above50 && Stochastics(StochD,StochK,StochS).K[0] < 50)
					{
						SetStopLoss("E Short1",CalculationMode.Price,highestHigh,UseSSO);
						SetStopLoss("E Short2",CalculationMode.Price,highestHigh,UseSSO);
						SetStopLoss("E Short3",CalculationMode.Price,highestHigh,UseSSO);
						SetStopLoss("E Short4",CalculationMode.Price,highestHigh,UseSSO);
						SetStopLoss("E Short5",CalculationMode.Price,highestHigh,UseSSO);
						
						SetStopLoss("F Short1",CalculationMode.Price,highestHigh,UseSSO);
						SetStopLoss("F Short2",CalculationMode.Price,highestHigh,UseSSO);
						SetStopLoss("F Short3",CalculationMode.Price,highestHigh,UseSSO);
						SetStopLoss("F Short4",CalculationMode.Price,highestHigh,UseSSO);
						SetStopLoss("F Short5",CalculationMode.Price,highestHigh,UseSSO);
						
						SetStopLoss("F2Rev Short1",CalculationMode.Price,highestHigh,UseSSO);
						SetStopLoss("F2Rev Short2",CalculationMode.Price,highestHigh,UseSSO);
						SetStopLoss("F2Rev Short3",CalculationMode.Price,highestHigh,UseSSO);
						SetStopLoss("F2Rev Short4",CalculationMode.Price,highestHigh,UseSSO);
						SetStopLoss("F2Rev Short5",CalculationMode.Price,highestHigh,UseSSO);
						
						SetStopLoss("P1 Short1",CalculationMode.Price,highestHigh,UseSSO);
						SetStopLoss("P1 Short2",CalculationMode.Price,highestHigh,UseSSO);
						SetStopLoss("P1 Short3",CalculationMode.Price,highestHigh,UseSSO);
						SetStopLoss("P1 Short4",CalculationMode.Price,highestHigh,UseSSO);
						SetStopLoss("P1 Short5",CalculationMode.Price,highestHigh,UseSSO);
						
						BESignalBar = CurrentBar;
						Above50 = false;
					}
				}
				
				if(TrailAllPositions)
				{
					double origStop = Position.AveragePrice+(Stop*TickSize);
					double newAllTargetsPrice = Math.Min(allTargetsPrice - (origStop-highestHigh),lastAllTargetsPrice);
					SetProfitTarget("E Short2",CalculationMode.Price,newAllTargetsPrice);
					SetProfitTarget("E Short3",CalculationMode.Price,newAllTargetsPrice);
					SetProfitTarget("E Short4",CalculationMode.Price,newAllTargetsPrice);
					SetProfitTarget("E Short5",CalculationMode.Price,newAllTargetsPrice);
					
					SetProfitTarget("F Short2",CalculationMode.Price,newAllTargetsPrice);
					SetProfitTarget("F Short3",CalculationMode.Price,newAllTargetsPrice);
					SetProfitTarget("F Short4",CalculationMode.Price,newAllTargetsPrice);
					SetProfitTarget("F Short5",CalculationMode.Price,newAllTargetsPrice);
					
					SetProfitTarget("F2Rev Short2",CalculationMode.Price,newAllTargetsPrice);
					SetProfitTarget("F2Rev Short3",CalculationMode.Price,newAllTargetsPrice);
					SetProfitTarget("F2Rev Short4",CalculationMode.Price,newAllTargetsPrice);
					SetProfitTarget("F2Rev Short5",CalculationMode.Price,newAllTargetsPrice);
					
					SetProfitTarget("P1 Short2",CalculationMode.Price,newAllTargetsPrice);
					SetProfitTarget("P1 Short3",CalculationMode.Price,newAllTargetsPrice);
					SetProfitTarget("P1 Short4",CalculationMode.Price,newAllTargetsPrice);
					SetProfitTarget("P1 Short5",CalculationMode.Price,newAllTargetsPrice);
					
					lastAllTargetsPrice = newAllTargetsPrice;
				}
				else if(TrailPosition5)
				{
					double origStop = Position.AveragePrice+(Stop*TickSize);
					double newT5price = Math.Min(T5price - (origStop-highestHigh),lastT5price);
					SetProfitTarget("E Short5",CalculationMode.Price,newT5price);
					SetProfitTarget("F Short5",CalculationMode.Price,newT5price);
					SetProfitTarget("F2Rev Short5",CalculationMode.Price,newT5price);
					SetProfitTarget("P1 Short5",CalculationMode.Price,newT5price);
					lastT5price = newT5price;
				}
			}
		}
				
		#endregion
		
		#region Protected Overrides
		protected override void OnOrderUpdate(Order order, double limitPrice, double stopPrice, int quantity, int filled,
  			double averageFillPrice, OrderState orderState, DateTime time, ErrorCode error, string nativeError)
		{
			
		}
		
		protected override void OnExecutionUpdate(Cbi.Execution execution, string executionId, double price, int quantity, 
			Cbi.MarketPosition marketPosition, string orderId, DateTime time)
		{
			
			if(execution.Name.Contains("P1 Long") || execution.Name.Contains("P1 Short"))
			{
				p1SignalTrend = 0;
				CancelEOrders();
				CancelFOrders();
				CancelF2RevOrders();
			}
			if(execution.Name.Contains("F2Rev Long") || execution.Name.Contains("F2Rev Short"))
			{
				f2RevSignalTrend = 0;
				CancelEOrders();
				CancelFOrders();
				CancelP1Orders();
			}
			if(execution.Name.Contains("F Long") || execution.Name.Contains("F Short"))
			{
				fSignalTrend = 0;
				CancelEOrders();
				CancelF2RevOrders();
				CancelP1Orders();
			}
			if(execution.Name.Contains("E Long") || execution.Name.Contains("E Short"))
			{
				eSignalTrend = 0;
				CancelFOrders();
				CancelF2RevOrders();
				CancelP1Orders();
			}
		}
		
		protected override void OnMarketData(MarketDataEventArgs marketDataUpdate)
		{
			if(PositionFlat) return;
			if(!UseTrailStop) return;
		    if(marketDataUpdate.MarketDataType != MarketDataType.Last) return;
			
			if(StopMovedToBE == false) CheckTrailStopTrigger(marketDataUpdate.Price);
		}  
		#endregion
		
		#region CancelOrders
		private void CancelEOrders()
		{
			if(EOrder1 != null) CancelOrder(EOrder1);
			if(EOrder2 != null) CancelOrder(EOrder2);
			if(EOrder3 != null) CancelOrder(EOrder3);
			if(EOrder4 != null) CancelOrder(EOrder4);
			if(EOrder5 != null) CancelOrder(EOrder5);
			
			EOrder1 = EOrder2 = EOrder3 = EOrder4 = EOrder5 = null;
		}
		
		private void CancelFOrders()
		{
			if(FOrder1 != null) CancelOrder(FOrder1);
			if(FOrder2 != null) CancelOrder(FOrder2);
			if(FOrder3 != null) CancelOrder(FOrder3);
			if(FOrder4 != null) CancelOrder(FOrder4);
			if(FOrder5 != null) CancelOrder(FOrder5);
			
			FOrder1 = FOrder2 = FOrder3 = FOrder4 = FOrder5 = null;
		}
		
		private void CancelF2RevOrders()
		{
			if(F2RevOrder1 != null) CancelOrder(F2RevOrder1);
			if(F2RevOrder2 != null) CancelOrder(F2RevOrder2);
			if(F2RevOrder3 != null) CancelOrder(F2RevOrder3);
			if(F2RevOrder4 != null) CancelOrder(F2RevOrder4);
			if(F2RevOrder5 != null) CancelOrder(F2RevOrder5);
			
			F2RevOrder1 = F2RevOrder2 = F2RevOrder3 = F2RevOrder4 = F2RevOrder5 = null;
		}
		
		private void CancelP1Orders()
		{
			if(P1Order1 != null) CancelOrder(P1Order1);
			if(P1Order2 != null) CancelOrder(P1Order2);
			if(P1Order3 != null) CancelOrder(P1Order3);
			if(P1Order4 != null) CancelOrder(P1Order4);
			if(P1Order5 != null) CancelOrder(P1Order5);
			
			P1Order1 = P1Order2 = P1Order3 = P1Order4 = P1Order5 = null;
		}
		#endregion
		
		#region SetTargetPrices
		private void SetTargetPrices(int Direction, double signalPrice)
		{
			if(Direction > 0)
			{
				if(TrailAllPositions)
				{
					allTargetsPrice = T2price = T3price = T4price = T5price = signalPrice + (100*TickSize);	
					return;
				}
				
				T2price = T3price = T4price = T5price = signalPrice + (T1*TickSize);
				
				for(int idx = 0; idx < 26; idx++)
				{
					if(pivotTargets[idx] > signalPrice+(T1*TickSize))
					{
						if(idx <= 22)
						{
							T2price = pivotTargets[idx];
							T3price = pivotTargets[idx+1];
							T4price = pivotTargets[idx+2];
							T5price = pivotTargets[idx+3];
						}
						else if(idx == 23)
						{
							T2price = pivotTargets[idx];
							T3price = pivotTargets[idx+1];
							T4price = T5price = pivotTargets[idx+2];
						}
						else if(idx == 24)
						{
							T2price = pivotTargets[idx];
							T3price = T4price = T5price = pivotTargets[idx+1];
						}
						else if(idx == 25)
						{
							T2price = T3price = T4price = T5price = pivotTargets[idx];
						}
						else
						{
							T2price = T3price = T4price = T5price = signalPrice + (T1+10*TickSize);
						}
						idx = 26;
					}
				}
			}
			else
			{
				if(TrailAllPositions)
				{
					allTargetsPrice = T2price = T3price = T4price = T5price = signalPrice - (100*TickSize);	
					return;
				}
				
				T2price = T3price = T4price = T5price = signalPrice - (T1*TickSize);
				
				for(int idx = 25; idx >= 0; idx--)
				{
					if(pivotTargets[idx] < signalPrice-(T1*TickSize))
					{
						if(idx >= 3)
						{
							T2price = pivotTargets[idx];
							T3price = pivotTargets[idx-1];
							T4price = pivotTargets[idx-2];
							T5price = pivotTargets[idx-3];
						}
						else if(idx == 2)
						{
							T2price = pivotTargets[idx];
							T3price = pivotTargets[idx-1];
							T4price = T5price = pivotTargets[idx-2];
						}
						else if(idx == 1)
						{
							T2price = pivotTargets[idx];
							T3price = T4price = T5price = pivotTargets[idx-1];
						}
						else if(idx == 0)
						{
							T2price = T3price = T4price = T5price = pivotTargets[idx];
						}
						else
						{
							T2price = T3price = T4price = T5price = signalPrice - (T1+10*TickSize);
						}
						idx = -1;
					}
				}
			}
			lastT5price = T5price;
		}
		#endregion
		
		#region ResetEOrderSettings
		private void ResetEOrderSettings(int Direction, bool reOrder)
		{
			if(State != State.Configure)
			{
				if(PositionFlat == false) return;
			}

			if(Direction > 0)
			{
				SetTargetPrices(Long,eSignalLongPrice);
				//SetTargetPrices(Long,Close[0]);
				
				SetProfitTarget("E Long1",CalculationMode.Ticks,T1);
				SetProfitTarget("E Long2",CalculationMode.Price,T2price-(TargetOffset*TickSize));
				SetProfitTarget("E Long3",CalculationMode.Price,T3price-(TargetOffset*TickSize));
				SetProfitTarget("E Long4",CalculationMode.Price,T4price-(TargetOffset*TickSize));
				SetProfitTarget("E Long5",CalculationMode.Price,T5price-(TargetOffset*TickSize));
			}
			
			if(Direction < 0)
			{
				SetTargetPrices(Short,eSignalShortPrice);
				//SetTargetPrices(Short,Close[0]);
				
				SetProfitTarget("E Short1",CalculationMode.Ticks,T1);
				SetProfitTarget("E Short2",CalculationMode.Price,T2price+(TargetOffset*TickSize));
				SetProfitTarget("E Short3",CalculationMode.Price,T3price+(TargetOffset*TickSize));
				SetProfitTarget("E Short4",CalculationMode.Price,T4price+(TargetOffset*TickSize));
				SetProfitTarget("E Short5",CalculationMode.Price,T5price+(TargetOffset*TickSize));	
			}
			
			SetStopLoss("E Long1",CalculationMode.Ticks,Stop,false);
			SetStopLoss("E Long2",CalculationMode.Ticks,Stop,false);
			SetStopLoss("E Long3",CalculationMode.Ticks,Stop,false);
			SetStopLoss("E Long4",CalculationMode.Ticks,Stop,false);
			SetStopLoss("E Long5",CalculationMode.Ticks,Stop,false);
			SetStopLoss("E Short1",CalculationMode.Ticks,Stop,false);
			SetStopLoss("E Short2",CalculationMode.Ticks,Stop,false);
			SetStopLoss("E Short3",CalculationMode.Ticks,Stop,false);
			SetStopLoss("E Short4",CalculationMode.Ticks,Stop,false);
			SetStopLoss("E Short5",CalculationMode.Ticks,Stop,false);
		}
		#endregion
		
		#region ResetFOrderSettings
		private void ResetFOrderSettings(int Direction, bool reOrder)
		{	
			if(State != State.Configure)
			{
				if(PositionFlat == false) return;
			}
						
			if(Direction > 0)
			{
				SetTargetPrices(Long,fSignalLongPrice);
				
				SetProfitTarget("F Long1",CalculationMode.Ticks,T1);
				SetProfitTarget("F Long2",CalculationMode.Price,T2price-(TargetOffset*TickSize));
				SetProfitTarget("F Long3",CalculationMode.Price,T3price-(TargetOffset*TickSize));
				SetProfitTarget("F Long4",CalculationMode.Price,T4price-(TargetOffset*TickSize));
				SetProfitTarget("F Long5",CalculationMode.Price,T5price-(TargetOffset*TickSize));
				lastT5price = T5price-(TargetOffset*TickSize);
			}
			if(Direction < 0)
			{
				SetTargetPrices(Short,fSignalShortPrice);
				
				SetProfitTarget("F Short1",CalculationMode.Ticks,T1);
				SetProfitTarget("F Short2",CalculationMode.Price,T2price+(TargetOffset*TickSize));
				SetProfitTarget("F Short3",CalculationMode.Price,T3price+(TargetOffset*TickSize));
				SetProfitTarget("F Short4",CalculationMode.Price,T4price+(TargetOffset*TickSize));
				SetProfitTarget("F Short5",CalculationMode.Price,T5price+(TargetOffset*TickSize));	 
			}
			
			SetStopLoss("F Long1",CalculationMode.Ticks,Stop,false);
			SetStopLoss("F Long2",CalculationMode.Ticks,Stop,false);
			SetStopLoss("F Long3",CalculationMode.Ticks,Stop,false);
			SetStopLoss("F Long4",CalculationMode.Ticks,Stop,false);
			SetStopLoss("F Long5",CalculationMode.Ticks,Stop,false);
			SetStopLoss("F Short1",CalculationMode.Ticks,Stop,false);
			SetStopLoss("F Short2",CalculationMode.Ticks,Stop,false);
			SetStopLoss("F Short3",CalculationMode.Ticks,Stop,false);
			SetStopLoss("F Short4",CalculationMode.Ticks,Stop,false);
			SetStopLoss("F Short5",CalculationMode.Ticks,Stop,false);
		}
		#endregion
		
		#region ResetF2RevOrderSettings
		private void ResetF2RevOrderSettings(int Direction, bool reOrder)
		{	
			if(State != State.Configure)
			{
				if(PositionFlat == false) return;
			}
						
			if(Direction > 0)
			{
				SetTargetPrices(Long,f2RevSignalLongPrice);
				
				SetProfitTarget("F2Rev Long1",CalculationMode.Ticks,T1);
				SetProfitTarget("F2Rev Long2",CalculationMode.Price,T2price-(TargetOffset*TickSize));
				SetProfitTarget("F2Rev Long3",CalculationMode.Price,T3price-(TargetOffset*TickSize));
				SetProfitTarget("F2Rev Long4",CalculationMode.Price,T4price-(TargetOffset*TickSize));
				SetProfitTarget("F2Rev Long5",CalculationMode.Price,T5price-(TargetOffset*TickSize));
				lastT5price = T5price-(TargetOffset*TickSize);
			}
			if(Direction < 0)
			{
				SetTargetPrices(Short,f2RevSignalShortPrice);

				SetProfitTarget("F2Rev Short1",CalculationMode.Ticks,T1);
				SetProfitTarget("F2Rev Short2",CalculationMode.Price,T2price+(TargetOffset*TickSize));
				SetProfitTarget("F2Rev Short3",CalculationMode.Price,T3price+(TargetOffset*TickSize));
				SetProfitTarget("F2Rev Short4",CalculationMode.Price,T4price+(TargetOffset*TickSize));
				SetProfitTarget("F2Rev Short5",CalculationMode.Price,T5price+(TargetOffset*TickSize));	 
			}
			
			SetStopLoss("F2Rev Long1",CalculationMode.Ticks,Stop,false);
			SetStopLoss("F2Rev Long2",CalculationMode.Ticks,Stop,false);
			SetStopLoss("F2Rev Long3",CalculationMode.Ticks,Stop,false);
			SetStopLoss("F2Rev Long4",CalculationMode.Ticks,Stop,false);
			SetStopLoss("F2Rev Long5",CalculationMode.Ticks,Stop,false);
			SetStopLoss("F2Rev Short1",CalculationMode.Ticks,Stop,false);
			SetStopLoss("F2Rev Short2",CalculationMode.Ticks,Stop,false);
			SetStopLoss("F2Rev Short3",CalculationMode.Ticks,Stop,false);
			SetStopLoss("F2Rev Short4",CalculationMode.Ticks,Stop,false);
			SetStopLoss("F2Rev Short5",CalculationMode.Ticks,Stop,false);
		}
		#endregion
		
		#region ResetP1OrderSettings
		private void ResetP1OrderSettings(int Direction, bool reOrder)
		{	
			if(State != State.Configure)
			{
				if(PositionFlat == false) return;
			}
						
			if(Direction > 0)
			{
				SetTargetPrices(Long,p1SignalLongPrice);
				
				SetProfitTarget("P1 Long1",CalculationMode.Ticks,T1);
				SetProfitTarget("P1 Long2",CalculationMode.Price,T2price-(TargetOffset*TickSize));
				SetProfitTarget("P1 Long3",CalculationMode.Price,T3price-(TargetOffset*TickSize));
				SetProfitTarget("P1 Long4",CalculationMode.Price,T4price-(TargetOffset*TickSize));
				SetProfitTarget("P1 Long5",CalculationMode.Price,T5price-(TargetOffset*TickSize));
				lastT5price = T5price-(TargetOffset*TickSize);
			}
			if(Direction < 0)
			{
				SetTargetPrices(Short,p1SignalShortPrice);

				SetProfitTarget("P1 Short1",CalculationMode.Ticks,T1);
				SetProfitTarget("P1 Short2",CalculationMode.Price,T2price+(TargetOffset*TickSize));
				SetProfitTarget("P1 Short3",CalculationMode.Price,T3price+(TargetOffset*TickSize));
				SetProfitTarget("P1 Short4",CalculationMode.Price,T4price+(TargetOffset*TickSize));
				SetProfitTarget("P1 Short5",CalculationMode.Price,T5price+(TargetOffset*TickSize));	 
			}
			
			SetStopLoss("P1 Long1",CalculationMode.Ticks,Stop,false);
			SetStopLoss("P1 Long2",CalculationMode.Ticks,Stop,false);
			SetStopLoss("P1 Long3",CalculationMode.Ticks,Stop,false);
			SetStopLoss("P1 Long4",CalculationMode.Ticks,Stop,false);
			SetStopLoss("P1 Long5",CalculationMode.Ticks,Stop,false);
			SetStopLoss("P1 Short1",CalculationMode.Ticks,Stop,false);
			SetStopLoss("P1 Short2",CalculationMode.Ticks,Stop,false);
			SetStopLoss("P1 Short3",CalculationMode.Ticks,Stop,false);
			SetStopLoss("P1 Short4",CalculationMode.Ticks,Stop,false);
			SetStopLoss("P1 Short5",CalculationMode.Ticks,Stop,false);
		}
		#endregion
		
		#region SetPivots
		private void SetPivotTargets()
		{
			pivotTargets[0] = Instrument.MasterInstrument.RoundToTickSize(KCPivots.CDR3[0]);
			pivotTargets[1] = Instrument.MasterInstrument.RoundToTickSize(KCPivots.CDR2[0]);
			pivotTargets[2] = Instrument.MasterInstrument.RoundToTickSize(KCPivots.CDR1[0]);
			pivotTargets[3] = Instrument.MasterInstrument.RoundToTickSize(KCPivots.CDPP[0]);
			pivotTargets[4] = Instrument.MasterInstrument.RoundToTickSize(KCPivots.CDS1[0]);
			pivotTargets[5] = Instrument.MasterInstrument.RoundToTickSize(KCPivots.CDS2[0]);
			pivotTargets[6] = Instrument.MasterInstrument.RoundToTickSize(KCPivots.CDS3[0]);
			pivotTargets[7] = Instrument.MasterInstrument.RoundToTickSize(KCPivots.PDR3[0]);
			pivotTargets[8] = Instrument.MasterInstrument.RoundToTickSize(KCPivots.PDR2[0]);
			pivotTargets[9] = Instrument.MasterInstrument.RoundToTickSize(KCPivots.PDR1[0]);
			pivotTargets[10] = Instrument.MasterInstrument.RoundToTickSize(KCPivots.PDPP[0]);
			pivotTargets[11] = Instrument.MasterInstrument.RoundToTickSize(KCPivots.PDS1[0]);
			pivotTargets[12] = Instrument.MasterInstrument.RoundToTickSize(KCPivots.PDS2[0]);
			pivotTargets[13] = Instrument.MasterInstrument.RoundToTickSize(KCPivots.PDS3[0]);
			pivotTargets[14] = Instrument.MasterInstrument.RoundToTickSize(KCPivots.R3R2[0]);
			pivotTargets[15] = Instrument.MasterInstrument.RoundToTickSize(KCPivots.R2R1[0]);
			pivotTargets[16] = Instrument.MasterInstrument.RoundToTickSize(KCPivots.R1PP[0]);
			pivotTargets[17] = Instrument.MasterInstrument.RoundToTickSize(KCPivots.PPS1[0]);
			pivotTargets[18] = Instrument.MasterInstrument.RoundToTickSize(KCPivots.PPS2[0]);
			pivotTargets[19] = Instrument.MasterInstrument.RoundToTickSize(KCPivots.PPS3[0]);
			pivotTargets[20] = Instrument.MasterInstrument.RoundToTickSize(KCPivots.PD50R3R2[0]);
			pivotTargets[21] = Instrument.MasterInstrument.RoundToTickSize(KCPivots.PD50R2R1[0]);
			pivotTargets[22] = Instrument.MasterInstrument.RoundToTickSize(KCPivots.PD50R1PP[0]);
			pivotTargets[23] = Instrument.MasterInstrument.RoundToTickSize(KCPivots.PD50PPS1[0]);
			pivotTargets[24] = Instrument.MasterInstrument.RoundToTickSize(KCPivots.PD50S1S2[0]);
			pivotTargets[25] = Instrument.MasterInstrument.RoundToTickSize(KCPivots.PD50S2S3[0]);
			
			Array.Sort(pivotTargets); // Sort pivots low to high
			
			// Set entry pivots (using pivots 14-25)
    for (int i = 14; i <= 25; i++)
    {
       entryPivots[i] = pivotTargets[i];
    }
			
		}
		#endregion
		
		#region PnL Routines
		
		private double GetInstrumentProfitLoss()
		{
			double positionValue = 0;
			if(State != State.Realtime) return positionValue;
			
			List<Cbi.Execution>	executions = new List<Cbi.Execution>();				
			List<Cbi.Execution>	acctExecutions = new List<Cbi.Execution>(this.Account.Executions.ToArray());
		
			foreach(Cbi.Execution execution in acctExecutions)
			{
				if(Instrument.FullName == execution.Instrument.FullName) executions.Add(execution);		
			}
			
			if(executions.Count != 0) positionValue = Cbi.SystemPerformance.Calculate(executions).AllTrades.TradesPerformance.Currency.CumProfit;
			
			return positionValue;
		}
		
		private double GetGlobalOpenProfitLoss()
		{
			double posValue = 0;
			List<Position> positions = new List<Position>(this.Account.Positions.ToArray());
			foreach(Position pos in positions)
			{		
				if(pos.MarketPosition != MarketPosition.Flat) posValue += pos.GetUnrealizedProfitLoss(Cbi.PerformanceUnit.Currency);
			}		
			return Math.Round(posValue,2,MidpointRounding.AwayFromZero);
		}
		#endregion
		
		#region Misc
		private bool TimeRangeOk()
		{
			if(ToTime(Time[0]) < ToTime(TradeBeginTime) || ToTime(Time[0]) > ToTime(TradeEndTime)) return false;
			else return true;
		}
		
		private void DisplayStatus()
		{
			WTrades = SystemPerformance.AllTrades.WinningTrades.Count;
			LTrades = SystemPerformance.AllTrades.LosingTrades.Count;
			TTrades = SystemPerformance.AllTrades.TradesPerformance.TradesCount;
			WinningPercentage = Math.Round((WTrades/TTrades)*100,2);
			TotalNet = Math.Round(SystemPerformance.AllTrades.TradesPerformance.Currency.CumProfit,2);
			PFactor = Math.Round(SystemPerformance.AllTrades.TradesPerformance.ProfitFactor,2);
			AvgTrade = Math.Round(TotalNet/TTrades,2);
			
			if(ShowStats) Draw.TextFixed(this,"TradeCount", "Trade Count = " + TTrades + ", Win Pct. " + WinningPercentage + ", Net " + TotalNet,TextPosition.TopLeft);
		}
		#endregion
		
		#region MarketPosition
		bool PositionFlat { get { return base.Position.MarketPosition == MarketPosition.Flat; } }
		bool PositionLong { get { return base.Position.MarketPosition == MarketPosition.Long; } }
		bool PositionShort { get { return base.Position.MarketPosition == MarketPosition.Short; } }
		bool TradingStocks { get { return base.Instrument.MasterInstrument.InstrumentType == InstrumentType.Stock; } }
		bool TradingFutures { get { return base.Instrument.MasterInstrument.InstrumentType == InstrumentType.Future; } }
		bool TradingForex { get { return base.Instrument.MasterInstrument.InstrumentType == InstrumentType.Forex; } }
		#endregion	
		
		#region Properties
		
		[NinjaScriptProperty]
		[PropertyEditor("NinjaTrader.Gui.Tools.TimeEditorKey")]
		[Browsable(true)][Display(Name="Trade Start Time", Order=1, GroupName="Time Range")]
		public DateTime TradeBeginTime { get; set; }
		
		[NinjaScriptProperty]
		[PropertyEditor("NinjaTrader.Gui.Tools.TimeEditorKey")]
		[Browsable(true)][Display(Name="Trade Stop Time", Order=2, GroupName="Time Range")]
		public DateTime TradeEndTime { get; set; }
		
		[Range(1, double.MaxValue)][Display(Name="Daily Profit Target", Order=1, GroupName="Profit and Loss")]
		public double DailyStopLimit { get; set; }
		
		[Range(1, double.MaxValue)][Display(Name="Daily Loss Limit", Order=2, GroupName="Profit and Loss")]
		public double DailyTargetLimit { get; set; }
		
		[NinjaScriptProperty]
		[Browsable(true)][Display(Name="E1", Order=1, GroupName="Trade Setups")]
		public OnOff CheckETrade { get; set; } 

		[NinjaScriptProperty]
		[Browsable(true)][Display(Name="F1", Order=3, GroupName="Trade Setups")]
		[RefreshProperties(RefreshProperties.All)]
		public OnOff CheckFTrade { get; set; } 
		
		[NinjaScriptProperty]
		[Browsable(true)][Display(Name="F2", Order=5, GroupName="Trade Setups")]
		public OnOff CheckF2ReversalTrade { get; set; } 
		
		[NinjaScriptProperty]
		[Browsable(true)][Display(Name="P1", Order=6, GroupName="Trade Setups")]
		public OnOff CheckP1Trade { get; set; } 
		
		[Browsable(true)][Display(Name="Trade Long Patterns Only", Order=7, GroupName="Trade Setups")]
		public bool TradeLong { get; set; }
		
		[Browsable(true)][Display(Name="Trade Short Patterns Only", Order=8, GroupName="Trade Setups")]
		public bool TradeShort { get; set; }
		
		[Range(0, int.MaxValue)][Display(Name="Initial Stop All Positions", Order=5, GroupName="Trade Options")]
		public int Stop	{ get; set; }
		
		[Browsable(true)][Display(Name="Use Trail Stop", Order=7, GroupName="Trade Options")]
		[RefreshProperties(RefreshProperties.All)]
		public bool UseTrailStop { get; set; }
		
		[Range(1, int.MaxValue)][Display(Name="Trail Stop Trigger to B/E", Order=8, GroupName="Trade Options")]
		public int TrailStopTrigger	{ get; set; }
		
		[Browsable(true)][Display(Name="Trail Position 5", Order=9, GroupName="Trade Options")]
		public bool TrailPosition5 { get; set; }
		
		[Browsable(true)][Display(Name="Trail Positions 2-5", Order=10, GroupName="Trade Options")]
		public bool TrailAllPositions { get; set; }
		
		[Range(0, int.MaxValue)][Display(Name="Position 1 Quantity", Order=11, GroupName="Trade Options")]
		[RefreshProperties(RefreshProperties.All)]
		public int Qty1	{ get; set; }
		
		[Range(0, int.MaxValue)][Display(Name="Position 2 Quantity", Order=21, GroupName="Trade Options")]
		[RefreshProperties(RefreshProperties.All)]
		public int Qty2	{ get; set; }
		
		[Range(0, int.MaxValue)][Display(Name="Position 3 Quantity", Order=31, GroupName="Trade Options")]
		[RefreshProperties(RefreshProperties.All)]
		public int Qty3	{ get; set; }
		
		[Range(0, int.MaxValue)][Display(Name="Position 4 Quantity", Order=41, GroupName="Trade Options")]
		[RefreshProperties(RefreshProperties.All)]
		public int Qty4	{ get; set; }
		
		[Range(0, int.MaxValue)][Display(Name="Position 5 Quantity", Order=51, GroupName="Trade Options")]
		[RefreshProperties(RefreshProperties.All)]
		public int Qty5	{ get; set; }
		
		[Range(0, int.MaxValue)][Display(Name="Position 1 Target", Order=12, GroupName="Trade Options")]
		public int T1	{ get; set; }
		
		[Browsable(false)][Range(0, int.MaxValue)][Display(Name="Position 2 Target", Order=22, GroupName="Trade Options")]
		public int T2	{ get; set; }
		
		[Browsable(false)][Range(0, int.MaxValue)][Display(Name="Position 3 Target", Order=32, GroupName="Trade Options")]
		public int T3	{ get; set; }
		
		[Browsable(false)][Range(0, int.MaxValue)][Display(Name="Position 4 Target", Order=42, GroupName="Trade Options")]
		public int T4	{ get; set; }
		
		[Browsable(false)][Range(0, int.MaxValue)][Display(Name="Position 5 Target", Order=52, GroupName="Trade Options")]
		public int T5	{ get; set; }
		
		[Range(0, int.MaxValue)][Display(Name="Target Offsett in Ticks", Order=55, GroupName="Trade Options")]
		public int TargetOffset	{ get; set; }
		
		[Browsable(false)][Display(Name="Show Strategy Statistics", Order=70, GroupName="Trade Options")]
		public bool ShowStats { get; set; }
		
		[Browsable(false)][Display(Name="Add Chart Indicator Display", Order=80, GroupName="Trade Options")]
		public bool AddChartIndicatorDisplay { get; set; }

		[Browsable(false)][Range(1, int.MaxValue)]
		[NinjaScriptProperty][Display(ResourceType = typeof(Custom.Resource), Name = "Strength", Order = 1, GroupName="Indicators")]
		public int Strength { get; set; }
		
		[NinjaScriptProperty][Display(Name="Trend Type", Order = 2, GroupName="Indicators")]
		private cMode Ma { get; set; }
       
		[NinjaScriptProperty][Browsable(true)]
		[Display(ResourceType = typeof(Custom.Resource), Name = "Moving Average", Order = 3, GroupName="Indicators")]
		public int MAPeriod { get; set; }

		[NinjaScriptProperty][Browsable(true)]
		[Display(ResourceType = typeof(Custom.Resource), Name = "Stochastic Period D", Order = 4, GroupName="Indicators")]
		public int StochD { get; set; }

		[NinjaScriptProperty][Browsable(true)]
		[Display(ResourceType = typeof(Custom.Resource), Name = "Stochastic Period K", Order = 5, GroupName="Indicators")]
		public int StochK { get; set; }

		[NinjaScriptProperty][Browsable(true)]
		[Display(ResourceType = typeof(Custom.Resource), Name = "Stochastic Smooth", Order = 6, GroupName="Indicators")]
		public int StochS { get; set; }

	[NinjaScriptProperty][Browsable(true)]
		[Display(ResourceType = typeof(Custom.Resource), Name = "Stochastic Upper Threshold", Order = 7, GroupName="Indicators")]
		public double StochThreshold55 { get; set; }
		
		[NinjaScriptProperty][Browsable(true)]
		[Display(ResourceType = typeof(Custom.Resource), Name = "Stochastic Lower Threshold", Order = 8, GroupName="Indicators")]
		public double StochThreshold45 { get; set; }
		
		[Range(1, int.MaxValue), NinjaScriptProperty]
		[Display(ResourceType = typeof(Custom.Resource), Name = "MACD Fast", GroupName = "Indicators", Order = 10)]
		public int Fast { get; set; }

		[Range(1, int.MaxValue), NinjaScriptProperty]
		[Display(ResourceType = typeof(Custom.Resource), Name = "MACD Slow", GroupName = "Indicators", Order = 11)]
		public int Slow	{ get; set; }
		
		[Range(1, int.MaxValue), NinjaScriptProperty]
		[Display(ResourceType = typeof(Custom.Resource), Name = "MACD Smooth", GroupName = "Indicators", Order = 12)]
		public int Smooth { get; set; }
		
		
		// TTF MACD Variables
		[Browsable(true)][Display(Name="Use TTF MACD Filter", Order=20, GroupName="Indicators")]
		[RefreshProperties(RefreshProperties.All)]
		public bool ttf_UseMacdFilter { get; set; }
		
		[Range(1, int.MaxValue), NinjaScriptProperty]
		[Display(ResourceType = typeof(Custom.Resource), Name = "TTF MACD Fast", GroupName = "Indicators", Order = 21)]
		public int ttf_Fast { get; set; }

		[Range(1, int.MaxValue), NinjaScriptProperty]
		[Display(ResourceType = typeof(Custom.Resource), Name = "TTF MACD Slow", GroupName = "Indicators", Order = 22)]
		public int ttf_Slow	{ get; set; }
		
		[Range(1, int.MaxValue), NinjaScriptProperty]
		[Display(ResourceType = typeof(Custom.Resource), Name = "TTF MACD Smooth", GroupName = "Indicators", Order = 23)]
		public int ttf_Smooth { get; set; }
		
		[NinjaScriptProperty][Browsable(true)]
		[Display(ResourceType = typeof(Custom.Resource), Name = "TTF MACD Upper Threshold", Order = 24, GroupName="Indicators")]
		public double ttf_UpperThreshold { get; set; }

		[NinjaScriptProperty][Browsable(true)]
		[Display(ResourceType = typeof(Custom.Resource), Name = "TTF MACD Lower Threshold", Order = 25, GroupName="Indicators")]
		public double ttf_LowerThreshold { get; set; }
	
		// HTF Settings
		[Browsable(true)][Display(Name="Use HTF Filters", Order=0, GroupName="HTF Strategy Options")]
		[RefreshProperties(RefreshProperties.All)]
		public bool UseHTF { get; set; }
			
		[NinjaScriptProperty]
		[Display(Name = "HTF Bar Type", GroupName = "HTF Strategy Options", Order = 1)]
		[RefreshProperties(RefreshProperties.All)]
		public BarsPeriodType htf_BarType { get; set; }
		
		[NinjaScriptProperty]
		[Display(Name = "Heiken Ashi Base Bar Type", GroupName = "HTF Strategy Options", Order = 2)]
		public BarsPeriodType htf_BaseBarType { get; set; }
		
		[NinjaScriptProperty]
		[Range(1, int.MaxValue)]
		[Display(Name = "HTF Bar Period", GroupName = "HTF Strategy Options", Order = 3)]
		public int htf_Period { get; set; }
		
		[Browsable(true)][Display(Name="Use HTF Trend Filter", Order=10, GroupName="HTF Strategy Options")]
		public bool htf_UseTrendFilter { get; set; }
		
		[Browsable(true)][Display(Name="Use HTF MACD Filter", Order=20, GroupName="HTF Strategy Options")]
		[RefreshProperties(RefreshProperties.All)]
		public bool htf_UseMacdFilter { get; set; }
		
		[Range(1, int.MaxValue), NinjaScriptProperty]
		[Display(ResourceType = typeof(Custom.Resource), Name = "HTF MACD Fast", GroupName = "HTF Strategy Options", Order = 21)]
		public int htf_Fast { get; set; }

		[Range(1, int.MaxValue), NinjaScriptProperty]
		[Display(ResourceType = typeof(Custom.Resource), Name = "HTF MACD Slow", GroupName = "HTF Strategy Options", Order = 22)]
		public int htf_Slow	{ get; set; }
		
		[Range(1, int.MaxValue), NinjaScriptProperty]
		[Display(ResourceType = typeof(Custom.Resource), Name = "HTF MACD Smooth", GroupName = "HTF Strategy Options", Order = 23)]
		public int htf_Smooth { get; set; }
		
		[NinjaScriptProperty][Browsable(true)]
		[Display(ResourceType = typeof(Custom.Resource), Name = "HTF MACD Upper Threshold", Order = 24, GroupName="HTF Strategy Options")]
		public double htf_UpperThreshold { get; set; }

		[NinjaScriptProperty][Browsable(true)]
		[Display(ResourceType = typeof(Custom.Resource), Name = "HTF MACD Lower Threshold", Order = 25, GroupName="HTF Strategy Options")]
		public double htf_LowerThreshold { get; set; }
		
		[Browsable(true)][Display(Name="Use HTF Stochastics Filter", Order=26, GroupName="HTF Strategy Options")]
		[RefreshProperties(RefreshProperties.All)]
		public bool htf_UseStochasticsFilter { get; set; }
		
		// TradingKCPivots variables
		[NinjaScriptProperty]
		[Display(ResourceType = typeof(Custom.Resource), Name = "PivotRange", GroupName = "Pivots Options", Order = 0)]
		public PivotRangeKC pivotRangeType { get; set; }

		[NinjaScriptProperty]
		[Display(ResourceType = typeof(Custom.Resource), Name = "HLCCalculationMode", GroupName = "Pivots Options", Order = 1)]
		[RefreshProperties(RefreshProperties.All)] // Update UI when value is changed
		public HLCCalculationModeKC priorDayHlc	{ get; set; }

		[NinjaScriptProperty]
		[Display(ResourceType = typeof(Custom.Resource), Name = "UserDefinedClose", GroupName = "Pivots Options", Order = 2)]
		private double userDefinedClose { get; set; }

		[NinjaScriptProperty]
		[Display(ResourceType = typeof(Custom.Resource), Name = "UserDefinedHigh", GroupName = "Pivots Options", Order = 3)]
		private double userDefinedHigh { get; set; }

		[NinjaScriptProperty]
		[Display(ResourceType = typeof(Custom.Resource), Name = "UserDefinedLow", GroupName = "Pivots Options", Order = 4)]
		private double userDefinedLow { get; set; }

		[NinjaScriptProperty]
		[Display(ResourceType = typeof(Custom.Resource), Name = "Width", GroupName = "Pivots Options", Order = 5)]
		public int width { get; set; }
		
		[Display(ResourceType = typeof(Custom.Resource), Name = "Show Pivot Zones", GroupName = "Pivots Options", Order = 10)]
		public bool showPivotZones { get; set; }

		[Display(ResourceType = typeof(Custom.Resource), Name = "Zone Area Width", GroupName = "Pivots Options", Order = 11)]
		public double pivotZoneWidth { get; set; }
		
		[Range(0, 100)][Display(ResourceType = typeof(Custom.Resource), Name = "Zone Area Opacity", GroupName = "Pivots Options", Order = 12)]
		public int pivotZoneOpacity { get; set; }
		
        #endregion	
		
		#region Custom Property Manipulation
        private void ModifyProperties(PropertyDescriptorCollection col)
		{
			if(CheckFTrade != OnOff.On)
			{
				col.Remove(col.Find("CancelESignalAfterFSignal", true));
			}
			if(Qty1 == 0)
			{
				col.Remove(col.Find("T1", true));
			}
			if(Qty2 == 0)
			{
				col.Remove(col.Find("T2", true));
			}
			if(Qty3 == 0)
			{
				col.Remove(col.Find("T3", true));
			}
			if(Qty4 == 0)
			{
				col.Remove(col.Find("T4", true));
			}
			if(Qty5 == 0)
			{
				col.Remove(col.Find("T5", true));
			}
			
			if(!UseTrailStop)
			{
				col.Remove(col.Find("TrailStopTrigger", true));
				col.Remove(col.Find("TrailPosition5", true));
				col.Remove(col.Find("TrailAllPositions", true));
			}
			
			if(!ttf_UseMacdFilter)
			{
				col.Remove(col.Find("ttf_Fast", true));
				col.Remove(col.Find("ttf_Slow", true));
				col.Remove(col.Find("ttf_Smooth", true));
				col.Remove(col.Find("ttf_UpperThreshold", true));
				col.Remove(col.Find("ttf_LowerThreshold", true));
			}
			if(!UseHTF)
			{
				col.Remove(col.Find("htf_BarType", true));
				col.Remove(col.Find("htf_BaseBarType", true));
				col.Remove(col.Find("htf_Period", true));
				col.Remove(col.Find("htf_UseTrendFilter", true));
				col.Remove(col.Find("htf_UseMacdFilter", true));
				col.Remove(col.Find("htf_Fast", true));
				col.Remove(col.Find("htf_Slow", true));
				col.Remove(col.Find("htf_Smooth", true));
				col.Remove(col.Find("htf_UpperThreshold", true));
				col.Remove(col.Find("htf_LowerThreshold", true));
			}
			if(htf_BarType != BarsPeriodType.HeikenAshi)
			{
				col.Remove(col.Find("htf_BaseBarType", true));
			}
			if(!htf_UseMacdFilter)
			{
				col.Remove(col.Find("htf_Fast", true));
				col.Remove(col.Find("htf_Slow", true));
				col.Remove(col.Find("htf_Smooth", true));
				col.Remove(col.Find("htf_UpperThreshold", true));
				col.Remove(col.Find("htf_LowerThreshold", true));
			}
		}
		#endregion
		
		#region ICustomTypeDescriptor Members
        public AttributeCollection GetAttributes(){ return TypeDescriptor.GetAttributes(GetType()); }
        public string GetClassName(){ return TypeDescriptor.GetClassName(GetType()); }
        public string GetComponentName(){ return TypeDescriptor.GetComponentName(GetType()); }
        public TypeConverter GetConverter(){ return TypeDescriptor.GetConverter(GetType()); }
        public EventDescriptor GetDefaultEvent(){ return TypeDescriptor.GetDefaultEvent(GetType()); }
        public PropertyDescriptor GetDefaultProperty(){ return TypeDescriptor.GetDefaultProperty(GetType()); }
        public object GetEditor(Type editorBaseType){ return TypeDescriptor.GetEditor(GetType(), editorBaseType); }
        public EventDescriptorCollection GetEvents(Attribute[] attributes){ return TypeDescriptor.GetEvents(GetType(), attributes); }
        public EventDescriptorCollection GetEvents(){ return TypeDescriptor.GetEvents(GetType()); }
        public PropertyDescriptorCollection GetProperties(Attribute[] attributes){
            PropertyDescriptorCollection orig 	= TypeDescriptor.GetProperties(GetType(), attributes);
            PropertyDescriptor[] arr 			= new PropertyDescriptor[orig.Count];
            orig.CopyTo(arr, 0);
            PropertyDescriptorCollection col 	= new PropertyDescriptorCollection(arr);
            ModifyProperties(col);
            return col;
        }
        public PropertyDescriptorCollection GetProperties(){ return TypeDescriptor.GetProperties(GetType()); }
        public object GetPropertyOwner(PropertyDescriptor pd){ return this; }
        #endregion	
	
	}
}