# Group Scheduler

Adian Larsen, Jace Nielson, Ben Seamons

We created a group scheduler that allows students to enter their individual schedules and find available times to meet as a group.
We wanted to make it easier for students to schedule meetings without having to ask every individual group member when they are available.

We also added the ability to create tasks, schedule work sessions, and view everything on a calendar.

## Tech Stack

Frontend: HTML, CSS, JavaScript

Backend: C# and ASP.NET Core

Data Storage: JSON

Testing: xUnit

## Prerequisites

.NET 8 SDK

Git

Web Browser

## Step By Step Setup

1. Clone the repository.

   git clone https://github.com/adianlarsen/Scheduler-Class-Project.git

2. Change directories into the project folder.

   cd Scheduler-Class-Project

3. Build the project. This will also download the packages needed
   to run the application.

   dotnet build GroupSchedulerApp

4. If you haven't already trusted the development certificate,
   run the following command.

   dotnet dev-certs https --trust

5. Run the application.

   dotnet run --project GroupSchedulerApp --urls "https://localhost:7001"

6. Open https://localhost:7001 in your web browser.

To stop the application, press Ctrl+C in the terminal.

You can also open GroupSchedulerApp GroupSchedulerApp.csproj in Visual Studio and press F5.

## How To Use The Application

When you first open the application, you can create a user and enter your schedule. You can either manually enter the times you are busy or import a schedule file.

From there you can create a group or join an existing group.
Once everyone has entered their schedules, you can select how long you want your meeting to be and find times that work for everyone in the group.

You can also create tasks, mark tasks as completed, schedule work sessions, and view your meetings and schedule on the calendar.

## Project Structure

We used a layered architecture for our project.

Controllers - Handle requests from the frontend.

Models - Contain the classes used throughout the project.

Repositories - Handle retrieving and updating data.

Services - Handle the scheduling logic.

Importers - Handle importing schedules.

Data - Handles reading and writing data to the JSON file.

wwwroot - Contains our HTML, CSS, and JavaScript files.

tests - Contains our automated tests.

## Data Storage

We decided to use JSON to store our data. All of the information is saved locally in the following file.

GroupSchedulerApp/App_Data/scheduler.json

This allows you to close the application and reopen it without losing any of the information you previously entered.

If you want to start over, you can stop the application and move the scheduler.json file out of the folder. A new one will be created when you save information again.

## Tests

To run our automated tests, run the following command from the main project folder.

dotnet test tests/GroupSchedulerApp.Tests

You can also run the tests in Visual Studio under Test > Run All Tests.

## Login Credentials and Sample Data

There are no login credentials needed to run the application.
You can create your own users through the website.

We would recommend creating at least two users with different schedules and adding them to the  same group so you can test the availability and meeting scheduling features.

## Canvas API

Originally we wanted students to be able to log into their Canvas account and have their classes automatically added to their schedule.

When we first attempted to use the Canvas API with a personal access token, we kept receiving a 403 Forbidden error. We then decided to switch to OAuth so students could sign into Canvas directly through our application.

After implementing OAuth, we found out that we needed a developer key from Snow College. We reached out to the IT department and were informed that Snow College does not give out developer keys
to students.

Because of this, we were unable to fully test the Canvas API. We decided to leave the code in our project in case we are able to get access to a developer key in the future.

We made it so that students can still manually enter their schedules or import a schedule file without having to use Canvas.

## Known Issues

- We were unable to get the Canvas API fully functional due to: not having access to a developer key.
- Users do not currently have individual passwords.
- Data is stored locally on the computer running the application.

## Future Improvements

If we were to continue working on this project, some things
we would like to add are:

- Fully functional Canvas integration
- User authentication
- A SQL database
- Meeting reminders
- Google Calendar integration
- Hosting the website so students can access it from different devices


## Team Contributions

### Adian Larsen

- Developed the frontend using HTML, CSS, and JavaScript.
- Connected the frontend to the backend API.
- Implemented scheduling, meeting availability, and calendar functionality.
- Implemented Canvas OAuth integration and alternative scheduling options.
- Worked on data storage and automated testing.
- Updated the README and coordinated team development.

### Jace Nielson

- Developed backend functionality for groups, tasks, and work sessions.
- Implemented schedule file importing and Canvas course retrieval.
- Worked on data storage and project configuration.
- Created automated tests for backend functionality.
- Responsible for additional automated testing and user testing.

### Ben Seamons

- Originally responsible for designing and developing the frontend.
- Frontend development and integration were ultimately completed by Adian, with Jace handling testing.