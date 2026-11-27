@echo off
title ModRar - Publish to GitHub
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\publish-github.ps1"
