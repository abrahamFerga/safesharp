#![allow(unused, non_snake_case)]
struct Person { Age: i32 }
fn person(age: i32) -> Box<Person> { Box::new(Person { Age: age }) }
struct Slot<T> { value: Option<T>, Changes: i32 }
impl<T> Slot<T> {
    fn new() -> Box<Self> { Box::new(Slot { value: None, Changes: 0 }) }
    fn IsEmpty(&self) -> bool { self.value.is_none() }
    fn Peek(&self) -> Option<&T> { self.value.as_ref() }
    fn Peek_mut(&mut self) -> Option<&mut T> { self.value.as_mut() }
    fn Put(&mut self, value: Option<T>) { self.value = value; self.Changes += 1; }
    fn Take(&mut self) -> Option<T> { let taken = self.value.take(); self.Changes += 1; taken }
}
struct Row<T> { items: Box<[Option<T>]> }
impl<T> Row<T> {
    fn new(size: i32) -> Box<Self> { Box::new(Row { items: (0..size).map(|_| None).collect() }) }
    fn at(&self, i: usize) -> Option<&T> { self.items[i].as_ref() }
    fn at_mut(&mut self, i: usize) -> Option<&mut T> { self.items[i].as_mut() }
    fn Put(&mut self, i: usize, value: Option<T>) { self.items[i] = value; }
    fn Take(&mut self, i: usize) -> Option<T> { Self::Move(&mut self.items[i]) }
    fn Move(slot: &mut Option<T>) -> Option<T> { slot.take() }
    fn Used(&self) -> i32 { let mut n = 0; for item in self.items.iter() { if item.is_some() { n += 1; } } n }
}
fn Run() -> i32 {
    let mut slot = Slot::new();
    println!("{}", slot.IsEmpty());
    slot.Put(Some(person(4)));
    slot.Peek_mut().unwrap().Age += 1;
    let taken = slot.Take();
    println!("{}", taken.as_ref().unwrap().Age);
    println!("{}", slot.IsEmpty());
    slot.Put(taken);
    slot.Put(Some(person(6)));
    let mut maybe = Slot::new();
    maybe.Put(None);
    println!("{}", maybe.IsEmpty());
    maybe.Put(slot.Take());
    println!("{}", maybe.Peek().unwrap().Age);
    let mut number = Slot::new();
    number.Put(Some(5));
    let first = number.Take().unwrap();
    println!("{}", first * 10 + number.Peek().copied().unwrap_or(0));
    let mut row = Row::new(3);
    row.Put(0, Some(person(1)));
    row.Put(2, maybe.Take());
    let other = row.at(2).unwrap().Age;
    row.at_mut(0).unwrap().Age += other;
    let moved = row.Take(0);
    row.Put(1, moved);
    println!("{}", row.Used());
    println!("{}", row.at(1).unwrap().Age);
    let mut numbers = Row::new(3);
    numbers.Put(1, Some(8));
    println!("{}", numbers.Used());
    return slot.Changes + maybe.Changes + row.at(1).unwrap().Age;
}
fn main() { std::process::exit(Run()); }
