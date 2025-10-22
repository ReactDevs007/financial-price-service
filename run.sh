#!/bin/bash

echo "Financial Price Service"
echo "========================================"
echo ""

if ! command -v dotnet &> /dev/null
then
    echo "Error: .NET SDK is not installed!"
    echo "Install from: https://dotnet.microsoft.com/download/dotnet/8.0"
    exit 1
fi

echo "Restoring packages..."
dotnet restore

if [ $? -ne 0 ]; then
    echo "Error: Failed to restore packages"
    exit 1
fi

echo "Building project..."
dotnet build

if [ $? -ne 0 ]; then
    echo "Error: Build failed"
    exit 1
fi

echo ""
echo "Starting service..."
echo "========================================"
echo "REST API & Swagger: http://localhost:5000"
echo "WebSocket:          ws://localhost:5000/ws"
echo ""

dotnet run
