//
// Copyright (C) 2021, NinjaTrader LLC <www.ninjatrader.com>.
// NinjaTrader reserves the right to modify or overwrite this NinjaScript component with each release.
//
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
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using NinjaTrader.NinjaScript;
using NinjaTrader.Core.FloatingPoint;
using NinjaTrader.NinjaScript.DrawingTools;
#endregion

//This namespace holds Indicators in this folder and is required. Do not change it. 
namespace NinjaTrader.NinjaScript.Indicators.TradingKC_Indicator_Suite
{
	public static class Tracker 
	{
		public const Int32 BUFFER_SIZE = 512; // Unmodifiable
	    public static String TRACKER_STATUS = "HEALTHY"; // Modifiable
		public static int KCE_InstancesConstructed = 0; // Modifiable
		public static int debugCount = 0; 
		public const int debugMax = 500; 
		
		public static String PROTO_VERSION = "TJ_001A";
		
		// Define a date range to debug -> This will be useful when narrowing down the focus day we're looking at 
	    public static DateTime startTime = new DateTime(2023, 4, 12, 10, 0, 0);
	    public static DateTime endTime   = new DateTime(2023, 4, 13, 13, 0, 0);
		
		public static bool debugActive = false; 
	}
	
	public class TradingKCExCon : Indicator
	{
		public TradingKCExCon()
		{
		}
		private const string version = "1.00.5";
		private const string GroupParameters = "Parameters            v" + version;
		
		private const string debugVersion = "1.00.3.0A"; 

		// 04/26/2023 - Changed SwingH and SwingL to private variables so chart template can be saved
		private SwingQueue SwingH, RestoreSwingH;
		private SwingQueue SwingL, RestoreSwingL;
		
		private Swing swing;
		private Series<double> Trend;
		private Series<double> Stoch;

		private double LastTrend;
		private int LastTrendChange;

		private int LastSwingHighBar, LastSwingLowBar;
		private double LastSwingHighPrice, LastSwingLowPrice;
		
		private double 	expSignalTrend, expSignalBar, expSignalPrice;
		private bool 	expFValue, expEValue;
		private string	expText, expText2, expCycle, expWave;
		
		private int 	restoreSwingHLastWave, restoreSwingLLastWave, restoreLastTrendChange;
		private double	restoreLastTrend;
		
		private int		LastUpTrendSignal = 9999, LastDownTrendSignal = 9999;
		
		private int SwingsCapacity;
		
		// Define state variables for wave and cycle tracking
		public bool isWaveActive;
		public bool isCycleActive;
		
		private bool wasWaveActive = false;
		private bool wasCycleActive = false;

		// Public method to get the current wave state
		public bool GetWaveActive()
		{
			//Print("Wave Active: " + isWaveActive + ", Wave: " + expWave + " on bar: " + CurrentBar);
    		return isWaveActive; 
		}

		// Public method to get the current cycle state
		public bool GetCycleActive()
		{
			//Print("Cycle Active: " + isCycleActive + ", Cycle: " + expCycle + " on bar: " + CurrentBar);
    		return isCycleActive; 
			
		}
		
		// Class-level variables
		private int currentFPlotNumber; // Tracks the current F-plot number
		private int previousWaveNumber; // Tracks the previous wave number
		
		[Browsable(false)]
		public int FPlotNumber { get { return currentFPlotNumber; } }

		[Browsable(false)]
		public int PreviousWaveNumber { get { return previousWaveNumber; } }

		// TJ:: 4_13_2023 6:33PM
		// 		A constructor was added because I want to properly track
		// 		How many of these TradingKCEandC objects are actually created
		// 		This should provide a clue into how many state changes occur
		//      per object instance
		
		private int StateChanges;
		
		private int barsSoFar; 
		
		/*
		public TradingKCExCon() 
		{
			// TJ:: 4_12_2023 10:21PM
			//      Track how many instances of this Indicator Object has been
			//      constructed so far...
			
			StateChanges = 0; 
			
			//Print("....... RUNNING PROTYPE VERSIOIN: " + Tracker.PROTO_VERSION);
			//Print(".. NOTE -> This VERSION is running off the %K STOCHASTICS not the %D " ); 
			//Print("\nA new TradingKCEandC object has been instantiated... total instances so far ->  " + Tracker.KCE_InstancesConstructed); 
			
			Tracker.KCE_InstancesConstructed++; 
		}
		*/
		
		protected override void OnStateChange()
		{
			this.StateChanges++; 

			if (State == State.SetDefaults)
			{
				Description = "";
				Name = "TradingKCExCon";
				Calculate = Calculate.OnBarClose;
				IsAutoScale = false;
				IsOverlay = true;
				ArePlotsConfigurable = true;
				
				// TJ:: 4_13_2023 6:03PM -> This code was already commented out by previous DEV
				//DisplayInDataBox = false;
				//DrawOnPricePanel = false;
				//PaintPriceMarkers = false;
				
				Strength = 1;
				HighColor = new Stroke(Brushes.Lime, 1f);
				LowColor  = new Stroke(Brushes.Crimson, 1f);

				LastSwingHighBar = 0;
				LastSwingHighPrice = 0;
				
				MAPeriod = 50;
			
				StochD = 3;
				StochK = 5;
				StochS = 2;
				StochThreshold55 = 55;
				StochThreshold45 = 45;
				SwingsCapacity = 256;
				
				 // Initialize wave and cycle state variables
        		isWaveActive = false;
        		isCycleActive = false;
				
				
				AddPlot(new Stroke(Brushes.Transparent, 1), PlotStyle.Line, "Entries");                      // 0
				AddPlot(Brushes.Transparent, "SignalTrend");
				AddPlot(Brushes.Transparent, "SignalBar");
				AddPlot(Brushes.Transparent, "SignalPrice");
				AddPlot(Brushes.Transparent, "SignalFValue");
				AddPlot(Brushes.Transparent, "SignalCycle");
				AddPlot(Brushes.Transparent, "SignalWave");
			}
			else if (State == State.Configure)
			{
				
				// The Trend is a Series which relates to High Low etc 
				Trend = TradingKCTrend(ma, MAPeriod).Values[1];
				
				int trendCount = Trend.Count;
				
				
				Stoch = Stochastics(StochD, StochK, StochS).K;
			}
			else if (State == State.DataLoaded)
			{
				swing = Swing(Input, Strength);
				SwingH = new SwingQueue(this, SwingsCapacity);
				SwingL = new SwingQueue(this, SwingsCapacity);
				
				RestoreSwingH = new SwingQueue(this, SwingsCapacity);
				RestoreSwingL = new SwingQueue(this, SwingsCapacity);
			}

			if(ChartBars != null)
			{
				barsSoFar = ChartBars.Count;
			}
		}

		protected override void OnBarUpdate()
		{
			if (CurrentBar < BarsRequiredToPlot) return;
			
			expSignalTrend = expSignalBar = expSignalPrice = 0;
			expText = expText2 = expCycle = expWave = null;
			expFValue = expEValue = false;
			
			int c = 0;
			int p = c + 1;
			
            #region Find new swings
			
            // High swing
            int sbh = swing.SwingHighBar(p, 1, Strength);
			int swingHighBar = CurrentBar - sbh;
	
			DateTime barTime = Times[0][0];
			
			bool validDate = barTime >= Tracker.startTime && barTime <= Tracker.endTime;
			if(validDate && Tracker.debugCount < Tracker.debugMax) 
			{
				//Print("\n!!! The LastTrend has a value of  " + LastTrend + " and index c is: " + c + " and Trend[c] has a value of : " + Trend[c] ); 
				//Print("The value of CurrentBar is: " + CurrentBar); 
				//Print("The time is: " + Bars.GetTime(CurrentBar));
				//Tracker.debugCount++; 
			}
			
			// Finding New high
			if(sbh != -1 && !SwingH.ContainsKey(swingHighBar))
			{
				double swingHighPrice = !(Input is PriceSeries || Input is Bars) 
					? Input[sbh]
					: High[sbh];

				//Values[1][sbh] = swingHighPrice;

				var newSwing = new SwingPoint() 
				{ 
					StartBar = swingHighBar, 
					Price = swingHighPrice, 
					IsHigh = true,
					Trend = Trend[c],
					// Price must have put in a new high (this is the first wave or extension in a new trend)
					IsHH = LastSwingHighPrice < swingHighPrice	
				};
				
				SwingL.Enqueue(swingHighBar, newSwing);
				SwingH.Enqueue(swingHighBar, newSwing);
				LastSwingHighPrice = swingHighPrice;
			}

			// Low swing
			int sbl = swing.SwingLowBar(p, 1, Strength);
			int swingLowBar = CurrentBar - sbl;

			// Finding New low
			if(sbl != -1 && !SwingH.ContainsKey(swingLowBar))
			{
				double swingLowPrice = !(Input is PriceSeries || Input is Bars) 
					? Input[sbl]
					: Low[sbl];

				//Values[1][sbl] = swingLowPrice;

				var newLine = new SwingPoint() 
				{
					StartBar = swingLowBar, Price = swingLowPrice, IsHigh = false, Trend = Trend[c] 
				};
				
				SwingL.Enqueue(swingLowBar, newLine); 
				SwingH.Enqueue(swingLowBar, newLine);
			}
			#endregion
			
			/*
			if(CurrentBar == 77 || CurrentBar == 78 || CurrentBar == 79 || CurrentBar == 80)
			{
				Print(CurrentBar);
				Print(LastDownTrendSignal);
				Print(LastUpTrendSignal);
				Print(" ");
			}
			*/
				
			//if(CurrentBar == 78 || CurrentBar == 79) {}
			//else
			if(LastTrend != Trend[c])		// Reset count on trend change
			{
				// Deactivate waves and cycles when a trend change occurs
				isWaveActive = false;
				isCycleActive = false;
				// TODO -> Trend Alteration Tracker
	
				if(validDate && Tracker.debugCount < Tracker.debugMax)
				{
					//Print("\n!!! The LastTrend of: " + LastTrend + " not equal to the trend at the index of [c] which is: " + c + " and has a value of : " + Trend[c] ); 
					//Print("	This is supposedly creating a Reset Count on trend change.. So let's find out when this occurred"); 
					//Print("The value of CurrentBar is: " + CurrentBar); 
					//Print("The time is: " + Bars.GetTime(CurrentBar));
					//Tracker.debugCount++; 
				}
				
				
				/*
				/// NOT WORKING YET - KEEP TRYING
				/// 
				if(Trend[c] < 0 && LastDownTrendSignal < LastUpTrendSignal)
				{
					// Restore & Continue Downtrend	
					SwingH.LastWave = restoreSwingHLastWave;
					SwingL.LastWave = restoreSwingLLastWave;
					SwingH = RestoreSwingH;
					SwingL = RestoreSwingL;
					LastTrend = restoreLastTrend;
					LastTrendChange = restoreLastTrendChange;
				}
				else if(Trend[c] > 0 && LastUpTrendSignal < LastDownTrendSignal)
				{
					// Restore & Continue UpTrend	
					SwingH.LastWave = restoreSwingHLastWave;
					SwingL.LastWave = restoreSwingLLastWave;
					SwingH = RestoreSwingH;
					SwingL = RestoreSwingL;
					LastTrend = restoreLastTrend;
					LastTrendChange = restoreLastTrendChange;
				}
				else
				{
					restoreSwingHLastWave = SwingH.LastWave;
					restoreSwingLLastWave = SwingL.LastWave;
					RestoreSwingH = SwingH;
					RestoreSwingL = SwingL;
					
					LastTrend = Trend[c];
					LastTrendChange = CurrentBar - c;
					SwingH.LastWave = 0;
					SwingL.LastWave = 0;
				} 
				*/
				
				LastTrend = Trend[c];
				LastTrendChange = CurrentBar - c;
				SwingH.LastWave = 0;
				SwingL.LastWave = 0;
				
			}
			
			CalcWavesUp();
			CalcWavesDown();
        }
		
		#region CalcWavesUp
        private void CalcWavesUp()
        {
			if(SwingH.Count <= 0) return;
	
			int c = 0;
			int p = c + 1;
			
			// TJ -> 4_12_2023 -> 10:02PM
			// The 'key' are an array of integers
			// these keys get substantially larger as the script progresses... 
			
			// A SwingH is a custom Object that is laid out at the bottom of the program
			// It is of the Object class -> SwingQueue
			var keys = SwingH.Keys.ToArray();
			
			// TJ -> 4_13_2023 : 5:45PM
			// I definitely need to pull this one apart... It is using multiple lambdas in the same statement
			//     #DEBUG 2
			
			// SwingH is a SwingQueue
			int lastH = SwingH.Where(e => e.Value.IsHigh && e.Value.Wave > 0 && !e.Value.IsFailed)
				.Select(e => e.Key).LastOrDefault();
			
			//Print("The value of lastH is: " + lastH); 
			
			int lastL = SwingH.Where(e => !e.Value.IsHigh && e.Value.Wave > 0 && !e.Value.IsFailed)
				.Select(e => e.Key).LastOrDefault();

			//cycle all unmarked swings
			var lastSwingsL = SwingH.Where(e => e.Key > SwingH.LastWave && !e.Value.IsHigh);
			var lastSwingsH = SwingH.Where(e => e.Key > SwingH.LastWave && e.Value.IsHigh);
			
			double min = lastSwingsL.Count() > 0 ? min = lastSwingsL.Select(e => e.Value.Price).Min() : 0;
			double max = lastSwingsH.Count() > 0 ? max = lastSwingsH.Select(e => e.Value.Price).Max() : 0;
			
			// TJ: 4_16_2023 11:27PM
			// This nested ternary is a mess
			// I'm going to detangle this 
			
			/*
			int key = SwingH.LastWave > 0 
				? SwingH[SwingH.LastWave].IsHigh 
					? lastSwingsL.LastOrDefault(e => e.Value.Price == min).Key		// lowest low
					: lastSwingsH.LastOrDefault(e => e.Value.Price == max).Key		// highest high
				: SwingH.Where(e => e.Value.IsHigh).LastOrDefault().Key;
			*/
			
			int key = 0; 
			
			if(SwingH.LastWave > 0) 
			{	
				if(SwingH[SwingH.LastWave].IsHigh)
				{
					// the key is the last minimum prix	
					key = lastSwingsL.LastOrDefault(e => e.Value.Price == min).Key;
				}
				else 
				{
					key = lastSwingsH.LastOrDefault(e => e.Value.Price == max).Key;
				}
			}
			
			else
			{
				key = SwingH.Where(e => e.Value.IsHigh).LastOrDefault().Key;	
			}
			
			// TJ 4_14_2023 8:48PM
			// 	  I have a strong feeling this line here relating to swings being spoiled is the cause and or 
			//    a large contributor to the cycle switching colors and restarting the count too quickly
			//    output test code is below
			
			/*
			if(key != key2)
			{	
				Print("#### Logic BUG -> key: " + key + " does not eqaul key2 of: " + key2); 
			}
			*/
			//Print("The value of key is: " + key + " and the value of key2 is: " + key2); 
			
			if(LastTrendChange >= key)
			{	
				// TJ 4_14_2023 8:53PM
				// Adding debug output data to see what's going on under the hood here.
				
				DateTime barTime = Times[0][0];
				bool validDate = barTime >= Tracker.startTime && barTime <= Tracker.endTime;
						
				if(validDate && Tracker.debugCount < Tracker.debugMax)
				{
					//Print("!!! The LastTrendChange of: " + LastTrendChange + " is greater to or equal to the key of: " + key ); 
					//Print("	   the trend change is doing an early function return to exit immediately"); 
					//Print("The value of CurrentBar is: " + CurrentBar); 
					//Print("The time is: " + Bars.GetTime(CurrentBar));
					//Tracker.debugCount++; 
				}
				return;		// this swing spoiled by trend change
			}

			//int key = SwingH.LastOrDefault().Key;
			if(key == 0) 
			{	
				//Print("No swings has occured for this unit so returning immediately here."); 
				return;       // no swings yet	
			}

			int sb = CurrentBar - key;
			var val = SwingH[key];

			//Values[1][sb] = High[sb];

			// first wave high
			if(SwingH.LastWave == 0 && val.Trend > 0)	// trend up
			{
				val.CanWave = 1;

				// When, in the pullback, %D crosses and closes below 45, Wave 1 is established
				if(Stoch[sb] > StochThreshold55	&& Stoch[c] < StochThreshold45)
				{
					val.Wave = 1;
					SwingH.LastWave = key;
					//Print(val.StartBar + " " + val.Trend + " " + val.Wave);
					LastUpTrendSignal = val.StartBar;
					SwingH.Draw(val);
				}
			}
			
			// second (even) wave low
			if(SwingH.LastWave > 0 && !val.IsHigh && SwingH[SwingH.LastWave].IsHigh)
			{
				val.CanWave = SwingH[SwingH.LastWave].Wave + 1;

				// When, in the pullback, %D crosses and closes below 45, Wave 1 is established
				if(MRO(() => Stoch[0] < StochThreshold45, 1, sb) > 0 && Stoch[c] > StochThreshold55)
				{
					val.Wave = SwingH[SwingH.LastWave].Wave + 1;
					
					if(SwingH[SwingH.LastWave].Cycle > 0) val.Cycle = SwingH[SwingH.LastWave].Cycle + 1;
					SwingH.LastWave = key;
					//Print(val.StartBar + " " + val.Trend + " " + val.Wave);
					LastUpTrendSignal = val.StartBar;
					SwingH.Draw(val);
				}
			}
			
			// third (odd) wave high
			if(SwingH.LastWave > 0 && val.IsHigh && !SwingH[SwingH.LastWave].IsHigh)
			{
				val.CanWave = SwingH[SwingH.LastWave].Wave - SwingH[SwingH.LastWave].Cycle + 1;

				// When, in the pullback, %D crosses and closes below 45, Wave 1 is established
				if(Stoch[sb] > StochThreshold55 && Stoch[c] < StochThreshold45)
				{
					val.Wave = SwingH[SwingH.LastWave].Wave - SwingH[SwingH.LastWave].Cycle + 1;

					// Price must have had a bar open and close that was equal to or greater than the highest high in the previous Wave price.
					if(lastH > 0)
					{
						int lastBreak = MRO(() => Close[0] >= SwingH[lastH].Price 
							&& Open[0] >= SwingH[lastH].Price, 1, CurrentBar - lastH);

						// Failed wave
						if(lastBreak < 0)
						{
							//SwingH.LastWave = 0;
							if(SwingH[SwingH.LastWave].Cycle > 0) val.Cycle = SwingH[SwingH.LastWave].Cycle + 1;
							else
							{
								val.IsFailed = true;
								val.Cycle = 1;
							}
						}
					}

					SwingH.LastWave = key;
					//Print(val.StartBar + " " + val.Trend + " " + val.Wave);
					LastUpTrendSignal = val.StartBar;
					SwingH.Draw(val);
				}
				
				 	if (SwingH.LastWave > 0)
    				{
        				isWaveActive = true;
        				isCycleActive = false; // Ensure cycle is deactivated when wave is active
						// Add print here to track when wave is activated
    					//Print("Wave Active: " + isWaveActive + " on bar: " + CurrentBar);
    				}
					
					if (SwingH[SwingH.LastWave].Cycle > 0)
				{
    				isCycleActive = true;
    				isWaveActive = false;  // Deactivate wave when a cycle is active
					 // Add print here to track when cycle is activated
    				//Print("Cycle Active: " + isCycleActive + " on bar: " + CurrentBar);
				}
			}
		}
		#endregion

		#region CalcWavesDown
        private void CalcWavesDown()
        {
			if(SwingL.Count <= 0) return;
			
			int c = 0;
			int p = c + 1;
			var keys = SwingL.Keys.ToArray();
			int lastH = SwingL.Where(e => e.Value.IsHigh && e.Value.Wave > 0 
				&& !e.Value.IsFailed).Select(e => e.Key).LastOrDefault();
			int lastL = SwingL.Where(e => !e.Value.IsHigh && e.Value.Wave > 0 
				&& !e.Value.IsFailed).Select(e => e.Key).LastOrDefault();

			//cycle all unmarked swings
			var lastSwingsL = SwingL.Where(e => e.Key > SwingL.LastWave && !e.Value.IsHigh);
			var lastSwingsH = SwingL.Where(e => e.Key > SwingL.LastWave && e.Value.IsHigh);
			double min = lastSwingsL.Count() > 0 ? min = lastSwingsL.Select(e => e.Value.Price).Min() : 0;
			double max = lastSwingsH.Count() > 0 ? max = lastSwingsH.Select(e => e.Value.Price).Max() : 0;

			int key = SwingL.LastWave > 0 
				? !SwingL[SwingL.LastWave].IsHigh 
					? lastSwingsH.LastOrDefault(e => e.Value.Price == max).Key		// highest high
					: lastSwingsL.LastOrDefault(e => e.Value.Price == min).Key		// lowest low
				: SwingL.Where(e => !e.Value.IsHigh).LastOrDefault().Key;

			if(LastTrendChange >= key) return;		// this swing spoiled by trend change

			//int key = SwingL.LastOrDefault().Key; 
			if (key == 0) return;       // no swings yet

			int sb = CurrentBar - key;
			var val = SwingL[key];

			//Values[1][sb] = Low[sb];

			// first wave low
			if(SwingL.LastWave == 0&& val.Trend < 0)        // trend down
			{
				val.CanWave = 1;

				// When, in the pullback, %D crosses and closes above 55, Wave 1 is established
				if(Stoch[sb] < StochThreshold45 && Stoch[c] > StochThreshold55)
				{
					val.Wave = 1;
					SwingL.LastWave = key;
					//Print(val.StartBar + " " + val.Trend + " " + val.Wave);
					LastDownTrendSignal = val.StartBar;
					SwingL.Draw(val);
				}
			}

			// second (even) wave high 
			if(SwingL.LastWave > 0 && val.IsHigh && !SwingL[SwingL.LastWave].IsHigh)
			{
				val.CanWave = SwingL[SwingL.LastWave].Wave + 1;

				// When, in the pullback, %D crosses and closes above 55, Wave 1 is established
				if(MRO(() => Stoch[0] > StochThreshold55, 1, sb) > 0 && Stoch[c] < StochThreshold45)
				{
					val.Wave = SwingL[SwingL.LastWave].Wave + 1;
					if(SwingL[SwingL.LastWave].Cycle > 0) val.Cycle = SwingL[SwingL.LastWave].Cycle + 1;
					SwingL.LastWave = key;
					//Print(val.StartBar + " " + val.Trend + " " + val.Wave);
					LastDownTrendSignal = val.StartBar;
					SwingL.Draw(val);
				}
			}

			// third (odd) wave high 
			if(SwingL.LastWave > 0	&& !val.IsHigh && SwingL[SwingL.LastWave].IsHigh)
			{
				val.CanWave = SwingL[SwingL.LastWave].Wave - SwingL[SwingL.LastWave].Cycle + 1;

				// When, in the pullback, %D crosses and closes below 45, Wave 1 is established
				if(Stoch[sb] < StochThreshold45	&& Stoch[c] > StochThreshold55)
				{
					val.Wave = SwingL[SwingL.LastWave].Wave - SwingL[SwingL.LastWave].Cycle + 1;
					//val.Wave = SwingL[SwingL.LastWave].Wave + 1;

					// Price must have had a bar open and close that was equal to or greater than the highest high in the previous Wave price.
					if(lastL > 0)
					{
						int lastBreak = MRO(() => Close[0] <= SwingL[lastL].Price
							&& Open[0] <= SwingL[lastL].Price, 1, CurrentBar - lastL);

						// Failed wave
						if(lastBreak < 0)
						{
							//SwingL.LastWave = 0;
							if(SwingL[SwingL.LastWave].Cycle > 0) val.Cycle = SwingL[SwingL.LastWave].Cycle + 1;
							else
							{
								val.IsFailed = true;
								val.Cycle = 1;
							}
						}
					}
					SwingL.LastWave = key;
					//Print(val.StartBar + " " + val.Trend + " " + val.Wave);
					LastDownTrendSignal = val.StartBar;
					SwingL.Draw(val);
				}
				
				if (SwingL.LastWave > 0)  
    			{
        			isWaveActive = true;
        			isCycleActive = false; // Ensure cycle is deactivated when wave is active
					// Add print here to track when wave is activated
    				//Print("Wave Active: " + isWaveActive + " on bar: " + CurrentBar);
					
    			}
				if (SwingL[SwingL.LastWave].Cycle > 0)
				{
    				isCycleActive = true;
    				isWaveActive = false;  // Deactivate wave when a cycle is active
					// Add print here to track when cycle is activated
    				//Print("Cycle Active: " + isCycleActive + " on bar: " + CurrentBar);

				}
			}
		}
		#endregion

		#region Helpers

		public class SwingPoint
		{
			public NinjaTrader.NinjaScript.DrawingTools.Text Marker;
			public int StartBar;
			public int CanWave; //Candidate to be a new wave
			public int Wave;
			public int Cycle;
			public bool IsHigh;
			public bool IsFailed;
			public bool IsHH;
			public double Trend;
			public double Price;
        }
		
		// #SwingQueue
		public class SwingQueue : Dictionary<int, SwingPoint>
		{
			private TradingKCExCon instance;

			public int LastWave;

			public new void Enqueue(int bar, SwingPoint val)
			{
				// TJ:: 4_14_2023 6:09PM 
				//      'base' is a C# keyword refering to the 
				//       base class for a derived class
				//       so technically in this instance .Add should be a method within
				//       the C# Dictionary class. Which of course it is. 
				//       .Add is used to add a key -> value pair to a dictionary
				base.Add(bar, val);
				
				// TJ:: 4_14_2023 6:13PM   -> #NOTE001A
				// This if statement does nothing 
				// It was written by previous DEV and was commented out
				// I'm going to NOTE it with NOTE001A for future reference
				// it might be related to why we're getting unexpected results for some
				// indicators

				// Make it into a circular buffer
				if(Count > instance.SwingsCapacity)
				{
					//SwingLine toRemove = base.Dequeue();

					// Ray will be null if no ChartControl
					// if(toRemove.Ray != null)	instance.RemoveDrawObject(toRemove.Ray.Tag);
				}
			}

			public void Update(SwingPoint l)
			{
				Draw(l);
			}

			public void Draw(SwingPoint l)
			{
				if(instance.ChartControl != null
					//&& l.Type % 10 == 0
					)
				{
					
					Gui.Tools.SimpleFont TextFont = new Gui.Tools.SimpleFont() { Size = 14 };

					string lineName = string.Format("{0}_{1}", l.IsHigh ? "High" : "Low", l.StartBar);
					string cycle = ((char)(l.Cycle + 96)).ToString();
					string wave = l.Wave.ToString();

					string text = l.IsFailed 
						? string.Format("F{0}\n{1}", wave, cycle)
						: l.Cycle > 0 ? cycle : wave;

					string text2 = l.IsFailed ? string.Format("F{0}",wave) : " ";
					
					instance.Values[0][0] = 1;
					
					l.Marker = DrawingTools.Draw.Text(instance,
								lineName,
								false,
								text,
                                instance.CurrentBar - l.StartBar - instance.Displacement,
								l.Price, 
								20 * (l.IsHigh ? 1 : -1),
								l.Trend > 0 ? instance.HighColor.Brush : instance.LowColor.Brush,
								TextFont, TextAlignment.Center, Brushes.Transparent, Brushes.Transparent, 0);
					
					// Set values to pass to exposed variables
					instance.expSignalTrend = l.Trend;
					instance.expSignalBar = instance.CurrentBar - l.StartBar - instance.Displacement;
					instance.expSignalPrice = l.Price;
					instance.expFValue = text.Contains("F") ? true : false;	// sets expFValue to true
					instance.expText = text;
					instance.expText2 = text2;
					instance.expCycle = cycle;
					instance.expWave = wave;
					
					int number = Convert.ToInt32(wave);
					bool isOdd = number % 2 != 0;
					if(isOdd && instance.expFValue == false) instance.expEValue = true;
					else instance.expEValue = false;
				}
				
				if (l.IsFailed)
{
    // Access the parent instance (likely named `instance` in your indicator)
    instance.currentFPlotNumber = Convert.ToInt32(l.Wave); // Update current F-plot number
    instance.previousWaveNumber = instance.currentFPlotNumber > 1 
                                   ? instance.currentFPlotNumber - 1 
                                   : 0; // Track the previous wave
}


			}

			public void RemoveLine(SwingPoint l)
			{
				string lineName = string.Format("{0}_{1}", l.IsHigh ? "High" : "Low", l.StartBar);
				instance.RemoveDrawObject(lineName);
			}

			public SwingQueue(TradingKCExCon instance, int capacity) : base(capacity)
			{
				this.instance = instance;
			}
		}
		#endregion

		#region Properties
		[Browsable(false)][XmlIgnore()] public 	Series<double> Entries		{ get { return Values[0]; } }
		//[Browsable(false)][XmlIgnore()] public 	Series<double> SignalTrend	{ get { return Values[1]; } }
		//[Browsable(false)][XmlIgnore()] public  Series<double> SignalBar	{ get { return Values[2]; } }
		//[Browsable(false)][XmlIgnore()] public  Series<double> SignalPrice	{ get { return Values[3]; } }
		//[Browsable(false)][XmlIgnore()] public  Series<double> SignalFValue	{ get { return Values[4]; } }
		//[Browsable(false)][XmlIgnore()] public  Series<double> SignalCycle	{ get { return Values[5]; } }
		//[Browsable(false)][XmlIgnore()] public  Series<double> SignalWave	{ get { return Values[6]; } }
		
		[Browsable(false)]public double ExpSignalTrend 	{ get { Update(); return expSignalTrend; } }
		[Browsable(false)]public double ExpSignalBar 	{ get { Update(); return expSignalBar; } }
		[Browsable(false)]public double ExpSignalPrice	{ get { Update(); return expSignalPrice; } }
		[Browsable(false)]public bool 	ExpEValue 	 	{ get { Update(); return expEValue; } }
		[Browsable(false)]public bool 	ExpFValue 	 	{ get { Update(); return expFValue; } }
		[Browsable(false)]public string	ExpCycle		{ get { Update(); return expCycle; } }
		[Browsable(false)]public string	ExpWave 		{ get { Update(); return expWave; } }
		[Browsable(false)]public string	ExpText			{ get { Update(); return expText; } }
		[Browsable(false)]public string	ExpText2 		{ get { Update(); return expText2; } }
		
		[Browsable(false)]
		[Range(1, int.MaxValue), NinjaScriptProperty]
		[Display(ResourceType = typeof(Custom.Resource), Name = "Strength", GroupName = GroupParameters, Order = 1)]
		public int Strength { get; set; }
		
		private cMode ma = cMode.Slope;
		[NinjaScriptProperty][Display(Name="Trend Type", Order=2, GroupName="Trend")]
        public cMode Ma { get{ return ma; } set{ ma = value; } } // #ma -> ma code

		[NinjaScriptProperty][Browsable(true)]
		[Display(ResourceType = typeof(Custom.Resource), Name = "SMA Period", GroupName = GroupParameters, Order = 41)]
		public int MAPeriod { get; set; }

		[NinjaScriptProperty][Browsable(true)]
		[Display(ResourceType = typeof(Custom.Resource), Name = "Stochastic Period D", GroupName = GroupParameters, Order = 42)]
		public int StochD { get; set; }

		[NinjaScriptProperty][Browsable(true)]
		[Display(ResourceType = typeof(Custom.Resource), Name = "Stochastic Period K", GroupName = GroupParameters, Order = 43)]
		public int StochK { get; set; }

		[NinjaScriptProperty][Browsable(true)]
		[Display(ResourceType = typeof(Custom.Resource), Name = "Stochastic Smoothing Period", GroupName = GroupParameters, Order = 44)]
		public int StochS { get; set; }

		[NinjaScriptProperty][Browsable(true)]
		[Display(ResourceType = typeof(Custom.Resource), Name = "Stochastic Threshold Low", GroupName = GroupParameters, Order = 45)]
		public double StochThreshold45 { get; set; }

		[NinjaScriptProperty][Browsable(true)]
		[Display(ResourceType = typeof(Custom.Resource), Name = "Stochastic Threshold High", GroupName = GroupParameters, Order = 46)]
		public double StochThreshold55 { get; set; }

		[Display(ResourceType = typeof(Custom.Resource), Name = "High Color", GroupName = "NinjaScriptIndicatorVisualGroup", Order = 1800)]
		public Stroke HighColor { get; set; }

		[Display(ResourceType = typeof(Custom.Resource), Name = "Low Color", GroupName = "NinjaScriptIndicatorVisualGroup", Order = 1810)]
		public Stroke LowColor { get; set; }
		
		#endregion
	
	}
}

#region NinjaScript generated code. Neither change nor remove.

namespace NinjaTrader.NinjaScript.Indicators
{
	public partial class Indicator : NinjaTrader.Gui.NinjaScript.IndicatorRenderBase
	{
		private TradingKC_Indicator_Suite.TradingKCExCon[] cacheTradingKCExCon;
		public TradingKC_Indicator_Suite.TradingKCExCon TradingKCExCon(int strength, cMode ma, int mAPeriod, int stochD, int stochK, int stochS, double stochThreshold45, double stochThreshold55)
		{
			return TradingKCExCon(Input, strength, ma, mAPeriod, stochD, stochK, stochS, stochThreshold45, stochThreshold55);
		}

		public TradingKC_Indicator_Suite.TradingKCExCon TradingKCExCon(ISeries<double> input, int strength, cMode ma, int mAPeriod, int stochD, int stochK, int stochS, double stochThreshold45, double stochThreshold55)
		{
			if (cacheTradingKCExCon != null)
				for (int idx = 0; idx < cacheTradingKCExCon.Length; idx++)
					if (cacheTradingKCExCon[idx] != null && cacheTradingKCExCon[idx].Strength == strength && cacheTradingKCExCon[idx].Ma == ma && cacheTradingKCExCon[idx].MAPeriod == mAPeriod && cacheTradingKCExCon[idx].StochD == stochD && cacheTradingKCExCon[idx].StochK == stochK && cacheTradingKCExCon[idx].StochS == stochS && cacheTradingKCExCon[idx].StochThreshold45 == stochThreshold45 && cacheTradingKCExCon[idx].StochThreshold55 == stochThreshold55 && cacheTradingKCExCon[idx].EqualsInput(input))
						return cacheTradingKCExCon[idx];
			return CacheIndicator<TradingKC_Indicator_Suite.TradingKCExCon>(new TradingKC_Indicator_Suite.TradingKCExCon(){ Strength = strength, Ma = ma, MAPeriod = mAPeriod, StochD = stochD, StochK = stochK, StochS = stochS, StochThreshold45 = stochThreshold45, StochThreshold55 = stochThreshold55 }, input, ref cacheTradingKCExCon);
		}
	}
}

namespace NinjaTrader.NinjaScript.MarketAnalyzerColumns
{
	public partial class MarketAnalyzerColumn : MarketAnalyzerColumnBase
	{
		public Indicators.TradingKC_Indicator_Suite.TradingKCExCon TradingKCExCon(int strength, cMode ma, int mAPeriod, int stochD, int stochK, int stochS, double stochThreshold45, double stochThreshold55)
		{
			return indicator.TradingKCExCon(Input, strength, ma, mAPeriod, stochD, stochK, stochS, stochThreshold45, stochThreshold55);
		}

		public Indicators.TradingKC_Indicator_Suite.TradingKCExCon TradingKCExCon(ISeries<double> input , int strength, cMode ma, int mAPeriod, int stochD, int stochK, int stochS, double stochThreshold45, double stochThreshold55)
		{
			return indicator.TradingKCExCon(input, strength, ma, mAPeriod, stochD, stochK, stochS, stochThreshold45, stochThreshold55);
		}
	}
}

namespace NinjaTrader.NinjaScript.Strategies
{
	public partial class Strategy : NinjaTrader.Gui.NinjaScript.StrategyRenderBase
	{
		public Indicators.TradingKC_Indicator_Suite.TradingKCExCon TradingKCExCon(int strength, cMode ma, int mAPeriod, int stochD, int stochK, int stochS, double stochThreshold45, double stochThreshold55)
		{
			return indicator.TradingKCExCon(Input, strength, ma, mAPeriod, stochD, stochK, stochS, stochThreshold45, stochThreshold55);
		}

		public Indicators.TradingKC_Indicator_Suite.TradingKCExCon TradingKCExCon(ISeries<double> input , int strength, cMode ma, int mAPeriod, int stochD, int stochK, int stochS, double stochThreshold45, double stochThreshold55)
		{
			return indicator.TradingKCExCon(input, strength, ma, mAPeriod, stochD, stochK, stochS, stochThreshold45, stochThreshold55);
		}
	}
}

#endregion
