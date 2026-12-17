#![allow(unused, non_snake_case)]
struct Bag { Count: i32, Last: i32 }
impl Bag {
    fn Add(&mut self, item: i32) { self.Last = item; self.Count += 1; }
    fn Double(&mut self) -> i32 { self.Count *= 2; self.Count }
}
fn main() {
    let mut bag = Bag { Count: 0, Last: 0 };
    bag.Add(bag.Count + 5);
    bag.Add(bag.Last);
    let argument = bag.Double() + bag.Count;
    bag.Add(argument);
    std::process::exit(bag.Last * 10 + bag.Count);
}
