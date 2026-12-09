# Introduction

This document contains the requirements for the SbomMark project.

## Purpose

SbomMark generates CycloneDX and SPDX software bills of materials during .NET builds and embeds them in
NuGet packages and installers. A core library (SbomMarkCore), an MSBuild extension (SbomMarkMsbuild), and
a command-line tool (SbomMarkTool) share one engine.

## Scope

This requirements document covers:

- Delivery of the core library, the MSBuild extension, and the command-line tool packages
- The MSBuild pack hook of the MSBuild extension
- Command-line interface and options
- Self-validation framework
- Test result output formats
- Logging capabilities
- Multi-platform support
- Documentation generation
- CI/CD integration

## Audience

This document is intended for:

- Software developers working on SbomMark
- Quality assurance teams validating requirements
- Project stakeholders reviewing project scope
- Users understanding the tool's capabilities
