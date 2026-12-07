const calendar = document.getElementById("calendar");

const render = () => {
  const calendarHeader = document.createElement("section");
  calendarHeader.classList.add("calendarTitle");
  const title = document.createElement("div");
  title.id = "month";
  title.textContent = "November";
  calendarHeader.appendChild(title);
  calendar.appendChild(calendarHeader);
  const dayList = document.createElement("section");
  dayList.classList.add("calendarWeek");
  {
    const sunday = document.createElement("div");
    const monday = document.createElement("div");
    const tuesday = document.createElement("div");
    const wednesday = document.createElement("div");
    const thursday = document.createElement("div");
    const friday = document.createElement("div");
    const saturday = document.createElement("div");

    sunday.textContent = "sunday";
    monday.textContent = "monday";
    tuesday.textContent = "tuesday";
    wednesday.textContent = "wednesday";
    thursday.textContent = "thursday";
    friday.textContent = "friday";
    saturday.textContent = "saturday"; 

    dayList.appendChild(sunday);
    dayList.appendChild(monday);
    dayList.appendChild(tuesday);
    dayList.appendChild(wednesday);
    dayList.appendChild(thursday);
    dayList.appendChild(friday);
    dayList.appendChild(saturday);

    sunday.classList.add("daysOfWeek");
    monday.classList.add("daysOfWeek");
    tuesday.classList.add("daysOfWeek");
    wednesday.classList.add("daysOfWeek");
    thursday.classList.add("daysOfWeek");
    friday.classList.add("daysOfWeek");
    saturday.classList.add("daysOfWeek");
  }

  calendar.appendChild(dayList);

  let currentDay = -1;
  let isNull = false;
  for (let i = 1; i < 6; i++) {
    const row = document.createElement("section");
    row.classList.add("calendarRow");
    row.id = `row${i}`;

    for (let j = 0; j < 7; j++) {
      const day = document.createElement("div");
      if (currentDay > 31 || currentDay < 1) {
        isNull = true;
      }
      const dayHead = document.createElement("div");
      dayHead.classList.add("dayHead");
      const textContent = document.createElement("div");
      textContent.classList.add("content");
      if (isNull == true) {
        day.classList.add("daySpacer");
        isNull = false;
      } else {
        day.classList.add("dayCard");
        // textContent.textContent = "test";
        textContent.id=`day${currentDay}`
      }
      dayHead.textContent = currentDay;
      currentDay++;
      day.appendChild(dayHead);
      day.appendChild(textContent);
      row.appendChild(day);
    }
    calendar.appendChild(row);
  }
  editDays();
};

const editDays = () =>{
    const day2 = document.getElementById("day2");
    day2.textContent = "Cool event 12-3";
    // this is where we would actually put the different events if we had any
}




render();