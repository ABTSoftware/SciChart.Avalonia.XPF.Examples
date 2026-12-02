// *************************************************************************************
// SCICHART® Copyright SciChart Ltd. 2011-2026. All rights reserved.
//
// Web:     http://www.scichart.com
// Support: support@scichart.com
// Sales:   sales@scichart.com
//
// RealtimeWaterfall3DChart.xaml.cs is part of the SCICHART® Examples. Permission is hereby granted
// to modify, create derivative works, distribute and publish any part of this source
// code whether for commercial, private or personal use.
//
// The SCICHART® examples are distributed in the hope that they will be useful, but
// without any warranty. It is provided "AS IS" without warranty of any kind, either
// expressed or implied.
// *************************************************************************************
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using SciChart.Charting3D.Model.DataSeries.Waterfall;
using SciChart.Examples.ExternalDependencies.Data;

namespace SciChart.Examples.Examples.Charts3D.CreateRealtime3DCharts
{
    /// <summary>
    /// Interaction logic for RealtimeWaterfall3DChart.xaml
    /// </summary>
    public partial class RealtimeWaterfall3DChart : UserControl
    {
        // Data Sample Rate (sec) 
        private readonly double dt = 0.02;

        // The current time
        private double t;

        // Number of slices generated so far; drives the slow drift of the tone frequencies
        private long _slice;

        // Running phase of each tone, so the signal stays continuous while its frequency drifts
        private readonly double[] _tonePhase = new double[3];

        private WaterfallDataSeries3D<double> _waterfallDataSeries;
        private readonly Random _random;

        private readonly FFT2 _transform;
        private int _transformSize;

        private double[] _real;
        private double[] _imaginary;

        private readonly int _pointsPerSlice = 1024;
        private readonly int _maxSliceCount = 20;

        private DispatcherTimer _timerNewDataUpdate;

        public RealtimeWaterfall3DChart()
        {
            InitializeComponent();

            _random = new Random();
            _transform = new FFT2();

            Loaded += OnLoaded;
        }

        private void OnTimerTick(object sender, EventArgs e)
        {
            var generatedRow = GenerateDataRow();

            _waterfallDataSeries.PushRow(generatedRow);
        }

        private void OnLoaded(object sender, RoutedEventArgs routedEventArgs)
        {
            // Initialize FFT
            _transform.init((uint) Math.Log(_pointsPerSlice, 2));
            _transformSize = _pointsPerSlice * 2;

            _real = new double[_transformSize];
            _imaginary = new double[_transformSize];

            // Initialize WaterfallDataSeries3D
            _waterfallDataSeries = new WaterfallDataSeries3D<double>(_pointsPerSlice, _maxSliceCount)
            {
                StartX = 10,
                StepX = 1,
                StartZ = 25,
                StepZ = 10
            };

            WaterfallSeries.DataSeries = _waterfallDataSeries;
            MeshSeries.DataSeries = _waterfallDataSeries;
        }

        // NOTE: The purpose of this function is to simply generate some random data to display in the waterfall chart
        // Each row is _pointsPerSlice wide and there are _maxSliceCount slices in the waterfall.
        // The signal is a few tones whose frequencies drift slowly, so their peaks wander across the spectrum
        // from one slice to the next, plus a noise floor and occasional short bursts at random frequencies.
        private double[] GenerateDataRow()
        {
            var generatedRow = new double[_pointsPerSlice];

            _slice++;
            double drift = _slice * 0.02;

            // Tone frequencies in Hz (the Nyquist frequency is 1 / (2 * dt) = 25 Hz)
            double[] frequencies =
            {
                3.0 + 2.0 * Math.Sin(drift),              // sweeps between 1 and 5 Hz
                9.0 + 4.0 * Math.Sin(0.63 * drift + 1.0), // sweeps between 5 and 13 Hz
                17.0 + 1.5 * Math.Sin(1.37 * drift + 2.0) // wobbles around 17 Hz
            };

            // A new random amplitude for every tone in every slice
            double[] amplitudes =
            {
                _random.Next(8, 20),
                _random.Next(4, 14),
                _random.Next(2, 10)
            };

            // An occasional short burst at a random frequency, and a noise floor that varies per slice
            bool hasBurst = _random.NextDouble() < 0.15;
            double burstFrequency = 1.0 + _random.NextDouble() * 22.0;
            double burstAmplitude = _random.Next(5, 15);
            double noiseLevel = 0.2 + _random.NextDouble() * 0.6;

            for (int i = 0; i < _transformSize; i++)
            {
                double y = 0;
                for (int k = 0; k < frequencies.Length; k++)
                {
                    // A slight vibrato (+/- 0.15 Hz) widens each peak into a ridge that is easy to see
                    double frequency = frequencies[k] + 0.15 * Math.Sin(2 * Math.PI * (k + 1) * i / _transformSize);
                    _tonePhase[k] += 2 * Math.PI * frequency * dt;
                    y += amplitudes[k] * Math.Sin(_tonePhase[k]);
                }

                if (hasBurst)
                {
                    y += burstAmplitude * Math.Sin(2 * Math.PI * burstFrequency * t);
                }

                y += noiseLevel * (_random.NextDouble() * 2.0 - 1.0);

                // Hann window: keeps each tone a sharp peak instead of smearing it across the whole spectrum
                double window = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (_transformSize - 1));

                _real[i] = y * window;
                _imaginary[i] = 0;

                t += dt;
            }

            // Keep the phases small, so they don't lose precision over a long run
            for (int k = 0; k < _tonePhase.Length; k++)
            {
                _tonePhase[k] %= 2 * Math.PI;
            }

            // Do an FFT
            _transform.run(_real, _imaginary);

            // Convert FFT back to magnitude (required for a meaningful output in our test data)
            for (int i = 0; i < _pointsPerSlice; i++)
            {
                double magnitude = Math.Sqrt(_real[i] * _real[i] + _imaginary[i] * _imaginary[i]);
                generatedRow[i] = Math.Log10(Math.Max(magnitude, 1e-6));
            }

            return generatedRow;
        }

        private void OnExampleLoaded(object sender, RoutedEventArgs e)
        {
            if (_timerNewDataUpdate == null)
            {
                _timerNewDataUpdate = new DispatcherTimer(DispatcherPriority.Render);
                _timerNewDataUpdate.Tick += OnTimerTick;
                _timerNewDataUpdate.Interval = TimeSpan.FromMilliseconds(25);
                _timerNewDataUpdate.Start();
            }
        }

        private void OnExampleUnloaded(object sender, RoutedEventArgs e)
        {
            if (_timerNewDataUpdate != null)
            {
                _timerNewDataUpdate.Stop();
                _timerNewDataUpdate = null;
            }
        }

        private void SelectedTypeChanged(object sender, SelectionChangedEventArgs e)
        {
            var isWaterfallRunning = e.AddedItems[0].Equals("Waterfall");

            if (WaterfallSeries != null && MeshSeries != null)
            {
                WaterfallSeries.IsVisible = isWaterfallRunning;
                MeshSeries.IsVisible = !isWaterfallRunning;
                CTRLButton.IsEnabled = isWaterfallRunning;
            }
        }
    }
}