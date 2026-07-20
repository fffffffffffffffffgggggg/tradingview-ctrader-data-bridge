# TradingView to cTrader Data Bridge

A personal project that transfers custom VWAP indicator data from TradingView into cTrader using Pine Script, JavaScript and C#.

## Features

- Custom adaptive VWAP indicator
- Multi-symbol Pine Script export
- Browser-to-desktop data bridge
- HTTP + JSON communication
- Historical data logging
- Automated trading strategy

## Overview

This project was built to transfer custom VWAP indicator data from TradingView into cTrader in real time.

I originally built this project to automate my own trading workflow. TradingView provided the market data and custom indicator calculations I needed, while cTrader provided the execution platform. Since there was no simple way to transfer custom Pine Script values between the two, I built a small data pipeline that connects them in real time.

The project is made up of several small components that each solve one part of the problem.

## Project Structure

### Pine Script

* **VWAP Bands** – A custom VWAP indicator with adaptive bands based on the largest price excursion between VWAP touches.
* **VWAP Export Hub** – Calculates the same indicator for multiple symbols using `request.security()` and exposes the values for export.

### Tampermonkey

A userscript that reads the exported values from the TradingView page, packages them as JSON, and sends them to a local HTTP server.

### cTrader

* **VwapDataReceiver** – Receives the JSON data, validates it, and continuously logs the values to CSV files.
* **VwapHistoryReader** – Reads the generated CSV files and reconstructs historical VWAP values inside cTrader.
* **VwapStrategyA** – An automated trading strategy that uses the imported VWAP data to execute trades according to my trading rules.

## Why I built this

The goal of this project was to learn how to connect different platforms together while solving a practical problem for my own trading.

Instead of relying on a single application, I built a workflow that combines Pine Script, JavaScript, HTTP communication, JSON serialization, file I/O, and C# to move data between independent programs.

## Technologies

* C#
* Pine Script v6
* JavaScript (Tampermonkey)
* HTTP
* JSON
* CSV
* cTrader API

## Current limitations

* The browser bridge depends on TradingView's page structure, so changes to the website could require updates.
* The project currently supports the symbols I trade most often (GER40 and EURUSD).
* Some configuration is hard coded because the project was designed for my personal workflow.

## Future improvements

* Configurable symbol list.
* More robust browser data extraction.
* Automatic recovery after restarting the system.
* Replace the CSV logging step with direct communication between components.
