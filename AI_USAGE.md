# שימוש ב-AI - חלק ג׳

## Prompt לדוגמה

> Make sure to check in every commit that each class is only as open as needed, with a private-first approach.

המטרה: שכל class יהיה סגור כברירת מחדל. התוצאה: ה-entities, ה-enums וה-DbSets הם `internal`. לפני כל commit של קוד, ה-build רץ עם ה-analyzers של .NET, שמזהירים על class שהוא `public` בלי צורך (CA1515). כל class שנשאר `public` נבדק: כשהוא הפך ל-`internal`, ה-build או ה-tests נכשלו.

## מה תיקנתי

ה-AI תכנן לקבל את `type` ו-`status` כ-enums. ב-review שביקשתי שמתי לב שה-JSON converter של .NET מקבל גם רשימות: `"Open, InProgress"` החזיר 200 ושינה את ה-ticket. ביקשתי לתקן, ועכשיו מתקבל רק ערך מדויק. יש לזה test שנכשל בלי התיקון.

## איך נבדק הקוד

- 24 integration tests מול ה-API ו-SQLite אמיתי, כולל אותו `eventId` פעמיים ו-10 פעמים במקביל. בלי ה-primary key, שני ה-tests האלה נכשלים.
- כשל יזום אחרי שמירת ה-event: ה-transaction עשתה rollback, ושליחה חוזרת הצליחה.
- ה-query וה-index מחלק א׳ נוסו על SQLite עם 20,000 rows.

## לפני Production

- DB מרכזי עם migrations ו-concurrency token.
- Authentication, rate limiting והגבלת אורך לשדות.
- Outbox ו-RabbitMQ, כמו בחלק א׳, עם scaling של ה-Workers לפי אורך ה-queue.
- Docker, CI וניטור.
- מגבלה ידועה: `occurredAt` רחוק בעתיד חוסם עדכונים הבאים של ה-ticket.
