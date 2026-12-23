#![allow(unused, non_snake_case)]
struct Item { Id: i32, Value: i32 }
fn item(id: i32) -> Box<Item> { Box::new(Item { Id: id, Value: id * 10 }) }
struct History<T> { entries: Vec<Option<T>> }
impl<T> History<T> {
    fn new() -> Self { History { entries: Vec::new() } }
    fn at(&self, i: usize) -> Option<&T> { self.entries[i].as_ref() }
    fn at_mut(&mut self, i: usize) -> Option<&mut T> { self.entries[i].as_mut() }
    fn Add(&mut self, entry: Option<T>) { self.entries.push(entry); }
    fn Skip(&mut self) { self.entries.push(None); }
    fn Missing(&self) -> i32 { let mut n = 0; for entry in &self.entries { if entry.is_none() { n += 1; } } n }
}
fn Pad<T>(value: T, length: usize) -> Vec<Option<T>> {
    let mut list = vec![Some(value)];
    while list.len() < length { list.insert(0, None); }
    list
}
fn main() {
    let mut items = History::new();
    items.Add(Some(item(1)));
    items.Skip();
    items.Add(None);
    items.at_mut(0).unwrap().Value += 1;
    let mut padded = Pad(item(3), 3);
    for i in &mut padded { if let Some(i) = i { i.Value -= 5; } }
    let mut same = padded;
    same.remove(0);
    std::process::exit(items.at(0).unwrap().Value + same.len() as i32);
}
