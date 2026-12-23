#![allow(unused, non_snake_case)]
struct Item { Value: i32 }
fn item(value: i32) -> Box<Item> { Box::new(Item { Value: value }) }
fn Swap<T>(a: &mut Option<T>, b: &mut Option<T>) { let held = a.take(); *a = b.take(); *b = held; }
fn Take<T>(slot: &mut Option<T>) -> Option<T> { let taken = slot.take(); *slot = None; taken }
fn Same<T>(value: T) -> T { value }
fn Twice<T>(value: T) -> T { Same(Same::<T>(value)) }
fn Drop<T>(value: T) { }
struct Chooser { First: bool }
impl Chooser { fn Choose<T>(&self, a: T, b: T) -> T { if self.First { return a; } return b; } }
fn Run() -> i32 {
    let mut a = Some(item(1));
    let mut b: Option<Box<Item>> = None;
    Swap(&mut a, &mut b);
    println!("{}", a.is_none());
    println!("{}", b.as_ref().unwrap().Value);
    let taken = Take(&mut b);
    println!("{}", b.is_none());
    Drop(Take(&mut b));
    let second = Chooser { First: false };
    let chosen = second.Choose(item(5), Twice(item(6)));
    Drop(taken);
    chosen.Value + second.Choose(1, 2) + Twice(20)
}
fn main() { std::process::exit(Run()); }
