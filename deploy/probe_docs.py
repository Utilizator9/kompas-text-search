import win32com.client
app5 = win32com.client.GetActiveObject("KOMPAS.Application.5")
app7 = app5.ksGetApplication7()
ad = app7.ActiveDocument
print("ActiveDocument:", None if ad is None else ad.Name)
docs = app7.Documents
n = docs.Count
print("Documents.Count:", n)
for i in range(n):
    try:
        d = docs.Item(i)
        print(i, d.Name)
    except Exception as e:
        print(i, "err", e)
