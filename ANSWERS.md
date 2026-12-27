# תשובות - חלק א׳

## 1. ארכיטקטורה ואמינות

1. קליטה: ה-API עושה ולידציה ל-event, שומר אותו ב-DB יחד עם רשומת Outbox באותה transaction, ומחזיר 202. ה-unique constraint על EventId חוסם duplicates, ו-event כפול מקבל אותו response.
2. פרסום: Background service קורא את ה-Outbox, עושה publish ל-RabbitMQ ומסמן Sent רק אחרי publisher confirm. ואז כשל בין השמירה ל-publish גורם לשליחה חוזרת ולא לאובדן.
3. עיבוד: המסירה היא at-least-once, ולכן ה-Worker רושם את EventId בטבלת ProcessedEvents (עם unique constraint) ומעדכן את ה-ticket באותה transaction. ה-ack נשלח רק אחרי ה-commit.
4. סדר: ה-status מתעדכן רק אם occurredAt חדש מהעדכון האחרון. אם ה-ticket עוד לא נוצר, ה-message חוזר ל-retry.
5. שגיאות: תקלה זמנית מקבלת מספר מוגבל של retries עם backoff. לאחר מכן ה-message עובר ל-Dead Letter Queue (DLQ).
6. לוגים: כל שלב כותב structured log עם correlationId, eventId ו-ticketId. ה-correlationId עובר ב-message headers, כך שחיפוש אחד מציג את כל ה-flow.
7. ניטור: יש alert על messages ב-DLQ ועל אירועים ב Outbox שממתינים יותר מדי זמן.

## 2. שאילתת Oracle SQL

SELECT TicketId, CustomerId, Subject, Status, UpdatedAt
FROM   Tickets
WHERE  CustomerId = :customerId
ORDER  BY UpdatedAt DESC, TicketId DESC
FETCH FIRST 10 ROWS ONLY;

ה-index המוצע:

CREATE INDEX IX_Tickets_Customer_Updated
    ON Tickets (CustomerId, UpdatedAt, TicketId);

למה ה-index הזה: ה-query מסנן לפי CustomerId, ולכן זה ה-column הראשון. ה-rows של כל לקוח כבר ממוינים ב-index לפי UpdatedAt, כך ש-Oracle יכול לקרוא אותם מהסוף להתחלה ולעצור אחרי 10, בלי sort על כל ה-tickets של הלקוח.

למה גם TicketId: הוא שומר על סדר עקבי כששני tickets עודכנו באותו זמן.

המחיר: כל update של ticket מעדכן גם את ה-index. זה שווה את זה כי בלעדיו כל query עושה full table scan ו-sort.

## 3. Code Review

### בעיה 1: Race Condition

שני requests עם אותו EventId יכולים לעבור את AnyAsync לפני שאחד מהם נשמר. בלי unique constraint ה-event יישמר ויפורסם פעמיים. עם unique constraint, אחד ה-requests ייכשל ב-exception שאינו מטופל.

פתרון: להגדיר unique constraint על EventId ב-DB, לתפוס רק את שגיאת ה-duplicate (DbUpdateException עם ה-error code המתאים) ולהחזיר response של "כבר התקבל". הבדיקה עם AnyAsync יכולה לחסוך עבודה, אבל היא לא ההגנה.

### בעיה 2: אובדן event (Dual Write)

אם SaveChangesAsync הצליח ו-PublishAsync נכשל, ה-event רשום ב-DB אבל לא הגיע ל-queue. ב-retry הבא AnyAsync ימצא אותו וידלג עליו, ולכן הוא לא יפורסם לעולם. היפוך הסדר לא פותר את הבעיה: אז event יכול להתפרסם בלי להישמר ב-DB.

פתרון: להשתמש ב-Outbox pattern. ה-event ורשומת ה-Outbox נשמרים באותה transaction, ותהליך נפרד עושה publish עם retries. ייתכן publish כפול, ולכן גם ה-consumer חייב להיות idempotent.

### בעיה 3: אין payload לשחזור

נשמר רק EventId. אם ה-publish נכשל, אין ב-DB את תוכן ה-event כדי לפרסם אותו שוב או לחקור את התקלה.

פתרון: לשמור את ה-payload, את זמן הקבלה ואת ה-publish status, ולכתוב log עם EventId בכל שגיאה.
