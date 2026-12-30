# InTakeWise

[![Build, test and deploy](https://github.com/DeanProgramming/InTakeWise/actions/workflows/main_intakewise.yml/badge.svg?branch=main)](https://github.com/DeanProgramming/InTakeWise/actions/workflows/main_intakewise.yml)
[![.NET 9](https://img.shields.io/badge/.NET-9.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![Azure App Service](https://img.shields.io/badge/Hosted_on-Azure_App_Service-0078D4?logo=microsoftazure)](https://intakewise.azurewebsites.net/)

**InTakeWise** is a full-stack nutrition and fitness application built with **ASP.NET Core MVC**. It turns everyday inputs—what a user ate, how they trained, what is in their pantry, and a photograph of a grocery receipt—into structured tracking data and personalised meal-planning suggestions.

The project combines traditional web application engineering with guarded OpenAI integrations, including strict response schemas, domain validation, request limits, timeouts, and safe failure handling.

## Live Demo

**[Open InTakeWise](https://intakewise.azurewebsites.net/)**

Select **Try the demo** on the login page to explore a fictional profile, meal and workout logs, pantry contents, and a generated shopping and meal plan.

The public demo is deliberately **read-only**.

- No account or password is required
- All displayed health and nutrition data is fictional
- Write requests and account-management routes are blocked
- Live OpenAI generation is disabled
- Pre-generated sample results remain available if OpenAI is unavailable

## Overview

InTakeWise brings several related fitness tasks into one application. Users can create a personal profile, calculate gym-day and non-gym-day nutrition targets, log meals and workouts in natural language, maintain a pantry, import groceries from a receipt image, and generate a meal plan that accounts for the food they already own.

The application uses **SQL Server** through **Entity Framework Core**, **ASP.NET Identity** for authentication, and the official **OpenAI .NET SDK** for AI-assisted analysis. It is deployed to **Azure App Service** through a GitHub Actions build, test, and deployment pipeline.

## Features

### Authentication and profile setup

- Account registration and sign-in with ASP.NET Identity
- Confirmed-account requirement and failed-login lockout protection
- Three-step onboarding flow for personal details, activity level, gym days, and fitness goal
- Separate calorie and macro targets for gym and non-gym days
- Whole-gram macro calculations that match daily calorie targets while respecting minimum protein and fat requirements
- Estimated weight and body-fat projections

### AI-assisted meal and workout logging

- Natural-language meal entry with estimated calories, protein, carbohydrates, fat, and fibre
- Natural-language workout entry with estimated activity, duration, intensity, and calories burned
- Strict JSON-schema responses followed by server-side domain validation
- Per-user burst limits, daily quotas, cancellation support, and explicit timeouts
- User-friendly error handling without exposing provider responses or sensitive input in logs

### Daily summary

- Meal status for breakfast, dinner, and tea
- Daily calories and macro totals
- Workout calories and net-calorie summary
- Progress against the user's gym-day or non-gym-day targets
- Europe/London-aware daily boundaries

### Pantry management

- Add, edit, and remove pantry items
- Case-insensitive food-name normalisation
- Duplicate merging by food name
- Compatible unit conversion across `mg`, `g`, `kg`, `ml`, and `l`
- Support for item, tin, can, pack, and bottle counts
- Clear validation when incompatible units cannot be combined
- Optimistic concurrency checks to prevent outdated pantry edits from overwriting newer changes
- Conflict notifications prompting users to review the latest pantry contents before saving again

### Receipt photo import

- Upload a JPG, PNG, or WebP grocery receipt of up to 10 MB
- Extract food and drink lines using OpenAI vision
- Reject unrelated or unreadable images safely
- Review, edit, add, or remove extracted rows before saving
- Validate up to 100 pantry items per submission
- Merge confirmed items into existing pantry quantities transactionally
- Prevent duplicate pantry updates when the same receipt submission is retried
- Detect conflicting changes to previously saved submissions
- Load a built-in fictional receipt when a real image is not available

Receipt images are processed for the current request and are not saved by InTakeWise. When the user confirms a receipt, the application stores the reviewed pantry items alongside a submission identifier and payload hash for duplicate detection.

### Shopping and meal planning

- Generate a shopping list and meal plan for the remaining days of the current week
- Use the user's profile, gym schedule, calorie targets, macro targets, and pantry contents
- Prefer existing pantry items and suggest only missing ingredients
- Save one current plan per user
- View daily meal overviews, ingredients, cooking steps, and nutrition totals
- Persist plan replacements inside a retryable EF Core transaction

## Core Workflows

### 1. Set up a profile

The guided profile wizard records age, gender selection, height, weight, normal activity level, gym days, and fitness goal. InTakeWise then calculates gym-day and non-gym-day calorie targets.

A dedicated macro calculator distributes these calories across protein, carbohydrates, and fat, accounting for the user's weight, fitness goal, and training schedule.

### 2. Log a meal or workout

The user writes a plain-language description. InTakeWise validates the input, requests a structured AI analysis, validates the returned values, and saves the result against the authenticated user and the current London-local day.

### 3. Build the pantry

Pantry items can be entered manually or extracted from a receipt photograph. Food names are normalised and compatible quantities are merged to prevent duplicate stock records.

Each pantry update increments a user-specific version number. If the pantry has changed since the user opened the page, outdated edits are rejected to protect newer changes.

Receipt submissions use a unique submission identifier and a hash of the reviewed items to prevent repeated requests from adding the same quantities twice.

### 4. Generate the current-week plan

InTakeWise combines the user's targets and scheduled gym days with their pantry contents. The resulting shopping list and daily meals are validated and saved as a single user-scoped plan.

## System Architecture

```mermaid
flowchart TD
    UI["Razor views and JavaScript"] --> Web["ASP.NET Core MVC and Identity"]
    Web --> Services["Application and domain services"]
    Services --> Data["EF Core and SQL Server"]
    Services --> AI["Guarded OpenAI integrations"]
```

The application is organised into four areas.

1. **Presentation layer**
   - MVC controllers and Razor views
   - View components and responsive CSS
   - Focused JavaScript modules for form rows, loading states, and demo feedback

2. **Application and domain layer**
   - Nutrition and macro target calculations
   - Meal and workout logging
   - Pantry normalisation and unit conversion
   - Receipt-image analysis and submission processing
   - Shopping-plan generation and validation
   - London-local clock abstraction

3. **Data and identity layer**
   - Entity Framework Core with SQL Server
   - ASP.NET Identity tables and user relationships
   - Foreign keys, unique indexes, length limits, and database check constraints
   - Retryable transactions for multi-step persistence
   - Optimistic concurrency control for pantry updates
   - Idempotent receipt submissions backed by database uniqueness constraints

4. **AI integration layer**
   - Lazily created OpenAI clients
   - Operation-specific models and timeouts
   - Strict JSON schemas and independent response parsers
   - Input validation, prompt-injection boundaries, per-user quotas, and sanitised logs

## Technology Stack

| Area | Technology |
| --- | --- |
| Web application | .NET 9, ASP.NET Core MVC, Razor Views |
| Authentication | ASP.NET Core Identity |
| Data access | Entity Framework Core |
| Database | SQL Server, SQLite for isolated automated tests |
| AI integration | OpenAI .NET SDK with structured JSON-schema output |
| Front end | HTML, CSS, JavaScript, Bootstrap |
| Testing | xUnit, `WebApplicationFactory`, EF Core SQLite, Coverlet |
| Delivery | GitHub Actions and Azure App Service |

## Data Model Highlights

| Entity | Responsibility |
| --- | --- |
| `UsersInformation` | Profile, activity settings, goals, and calculated targets |
| `FoodItem` | Normalised shared food identity and optional nutrition data |
| `PantryItem` | User-owned food quantity and unit |
| `ReceiptSubmission` | User-specific submission identifiers and payload hashes for duplicate detection |
| `MealLogEntry` | Daily meal input and analysed nutrition totals |
| `WorkoutLogEntry` | Workout description and analysed activity totals |
| `ShoppingList` | User's current generated plan |
| `ShoppingListItem` | Ingredients missing from the pantry |
| `ShoppingMealDay` | Daily meal details and nutrition totals |

All user-owned records are scoped by the authenticated Identity user. Foreign keys, uniqueness rules, and check constraints reinforce that separation and reject invalid stored values.

A `PantryVersion` property on the Identity user tracks pantry changes across manual edits and receipt imports.

## Security and Reliability

- Anti-forgery validation on state-changing MVC actions
- Confirmed accounts and a five-attempt login lockout policy
- Local-only return URL validation
- Passwordless, claim-identified demo account with read-only middleware
- Demo restrictions on profile and Identity-management routes
- Server-side input length, file size, file signature, enum, and numeric-range validation
- AI inputs treated as untrusted data
- Structured AI output with strict schema and domain-level validation
- Per-user request quotas and operation-specific timeouts
- Sanitised AI logs that use non-reversible user references
- Database foreign keys, unique indexes, and non-negative-value constraints
- Optimistic concurrency checks to prevent lost pantry updates
- Idempotent receipt processing using submission identifiers and SHA-256 payload hashes
- Serializable transactions for receipt imports
- Explicit cancellation and safe provider-failure handling

## Automated Tests

The solution currently contains **64 xUnit test methods covering 103 test cases** across unit, integration, and end-to-end smoke test suites.

Test coverage includes the following areas.

- Nutrition target calculations and boundary inputs
- Macro calculations across fitness goals, calorie targets, and training days
- Pantry unit conversions and incompatible units
- Missing and invalid pantry version handling
- Food-name normalisation
- AI input and response validation
- AI request limits
- Europe/London dates and daylight-saving transitions
- Receipt file signatures and size validation
- Equivalent and conflicting receipt submissions
- Rejection of invalid receipt items
- Demo read-only enforcement
- Account and return-URL security
- Database integrity and cross-user data isolation
- Meal-log replacement behaviour
- Login → profile → meal log → shopping plan smoke flow

Integration and smoke tests use an isolated SQLite database and test doubles for external services.

Run the complete suite using the following command.

```bash
dotnet test --configuration Release --collect:"XPlat Code Coverage"
```

GitHub Actions restores, builds, and tests every pull request targeting `main`. Pushes to `main` are deployed to Azure only after the build and tests succeed.

Test results and code coverage reports are uploaded as GitHub Actions artifacts.

## Running the Project Locally

### Prerequisites

- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)
- SQL Server or SQL Server LocalDB
- [`dotnet-ef`](https://learn.microsoft.com/ef/core/cli/dotnet) command-line tool (9.x)
- An OpenAI API key for live meal, workout, shopping-plan, and receipt analysis

The read-only demo uses seeded results and does not require an OpenAI API key.

### 1. Clone and restore

```bash
git clone https://github.com/DeanProgramming/InTakeWise.git
cd InTakeWise
dotnet restore
```

### 2. Configure development secrets

The following example uses SQL Server LocalDB on Windows.

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=(localdb)\MSSQLLocalDB;Database=InTakeWise;Trusted_Connection=True;MultipleActiveResultSets=true" --project InTakeWise/InTakeWise.csproj
dotnet user-secrets set "OpenAI:ApiKey" "YOUR_OPENAI_API_KEY" --project InTakeWise/InTakeWise.csproj
```

Use an appropriate SQL Server connection string on systems without LocalDB. Do not commit real credentials to `appsettings.json`.

### 3. Apply migrations

```bash
dotnet ef database update --project InTakeWise/InTakeWise.csproj --startup-project InTakeWise/InTakeWise.csproj
```

### 4. Run the application

```bash
dotnet run --project InTakeWise/InTakeWise.csproj --launch-profile https
```

Open the HTTPS address printed by ASP.NET Core in the terminal.

## Configuration

| Setting | Purpose | Required |
| --- | --- | --- |
| `ConnectionStrings:DefaultConnection` | SQL Server connection string | Yes |
| `OpenAI:ApiKey` or `OPENAI_API_KEY` | Enables live AI analysis and generation | For live AI only |
| `Demo:Enabled` | Enables the seeded, read-only portfolio demo | No |
| `Registration:ShowConfirmationLink` | Displays an account confirmation link for the portfolio build | No |
| `RunMigrationsOnStartup` | Applies pending EF Core migrations during application startup | No |
| `AiSafety` | Configures operation-specific timeouts, burst limits, and daily quotas | No |

Optional OpenAI model selections can also be changed through application configuration.

The current `appsettings.json` configuration allows 50 seconds for meal, workout, and receipt analysis, and 120 seconds for shopping-plan generation.

## Project Structure

| Path | Contents |
| --- | --- |
| `InTakeWise/Areas/Identity` | Account registration, login, confirmation, and recovery pages |
| `InTakeWise/Controllers` | MVC request and user-flow coordination |
| `InTakeWise/Data` | EF Core context, migrations, and demo seeders |
| `InTakeWise/Models` | Persisted domain entities |
| `InTakeWise/Services` | Business logic, parsers, calculations, receipt processing, and AI integrations |
| `InTakeWise/Security` | Demo restrictions and AI-access guard |
| `InTakeWise/Middleware` | Read-only demo enforcement and restricted-route handling |
| `InTakeWise/Validation` | Shared application limits |
| `InTakeWise/ViewModels` | Form inputs and presentation models |
| `InTakeWise/Views` | Razor UI |
| `InTakeWise/wwwroot` | CSS, JavaScript, and static assets |
| `InTakeWise.Tests` | Unit, integration, infrastructure, and smoke tests |
| `.github/workflows` | Build, test, artifact, and Azure deployment workflow |

## AI and Data Notes

- Meal, workout, and planning results are estimates and may be inaccurate.
- InTakeWise is not a medical service and does not replace qualified nutritional or medical advice.
- Live AI features send only the information required for the selected operation to OpenAI.
- Receipt images are not persisted by InTakeWise after analysis.
- Receipt submission identifiers and payload hashes are retained to prevent duplicate processing.
- The current portfolio build does not use analytics or advertising cookies.
- The public demo contains fictional data and does not perform live AI requests.

See the live application's [privacy page](https://intakewise.azurewebsites.net/Home/Privacy) for the current demonstration-build notice.

## Current Limitations and Next Steps

InTakeWise is a portfolio application. The main remaining improvements are listed below.

- Migrate from .NET 9 to .NET 10 LTS
- Add production email delivery and self-service account deletion

## Author

Built by **Dean Holland** as a personal software-development portfolio project.

GitHub: [DeanProgramming](https://github.com/DeanProgramming)
