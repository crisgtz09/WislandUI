# WislandUI

A modular desktop extension for Windows 11 focused on customizable desktop widgets, a floating control center, and native system integration.

## Development

WislandUI is in early development. The first milestone establishes the widget engine and its application interfaces before adding the Windows presentation layer.

## Architecture

WislandUI follows hexagonal architecture. The domain contains independent business rules, application ports define use cases and external contracts, and adapters connect the core to platform-specific services. Dependencies point toward the core.

The initial platform target is Windows 11 x64. The core and its automated tests are platform-independent.

## Roadmap

- Foundation and widget engine
- Desktop widgets
- Control center
- Settings
- Dynamic island
- Dock and launcher
- Window management
- Plugin SDK

The visual direction is inspired by the open-source [IslaUI](https://github.com/Yulian7G/IslaUI) project. WislandUI is an independent implementation.
