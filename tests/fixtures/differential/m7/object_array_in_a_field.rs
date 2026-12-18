#![allow(unused, non_snake_case)]
struct Item { Value: i32 }
fn item(value: i32) -> Option<Box<Item>> { Some(Box::new(Item { Value: value })) }
fn array(length: i32) -> Box<[Option<Box<Item>>]> { (0..length).map(|_| None).collect() }

struct Shelf { _items: Box<[Option<Box<Item>>]> }
impl Shelf {
    fn get(&self, i: i32) -> &Option<Box<Item>> { &self._items[i as usize] }
    fn get_mut(&mut self, i: i32) -> &mut Option<Box<Item>> { &mut self._items[i as usize] }
    fn Put(&mut self, i: i32, item: Box<Item>) { self._items[i as usize] = Some(item); }
}
fn Run() -> i32 {
    let mut s = Shelf { _items: array(3) };
    s.Put(0, Box::new(Item { Value: 3 }));
    s.Put(2, Box::new(Item { Value: 4 }));
    s.get_mut(2).as_mut().unwrap().Value += 10;
    let a = s.get(0);
    let b = s.get(2);
    return a.as_ref().unwrap().Value * 10 + b.as_ref().unwrap().Value;
}
fn main() { std::process::exit(Run()); }
