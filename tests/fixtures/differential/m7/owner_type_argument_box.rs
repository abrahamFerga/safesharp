#![allow(unused, non_snake_case)]
struct Person { Age: i32, Friend: Option<Box<Person>> }
fn person(age: i32) -> Box<Person> { Box::new(Person { Age: age, Friend: None }) }
struct Holder<T> { value: T, Reads: i32 }
impl<T> Holder<T> {
    fn new(value: T) -> Box<Self> { Box::new(Holder { value, Reads: 0 }) }
    fn Value(&self) -> &T { &self.value }
    fn Value_mut(&mut self) -> &mut T { &mut self.value }
    fn Counted(&mut self) -> &mut T { self.Reads += 1; &mut self.value }
    fn Set(&mut self, value: T) { self.value = value; }
}
fn AgeIn(b: &Box<Holder<Box<Person>>>) -> i32 { b.Value().Age }
fn Older(mut b: Box<Holder<Box<Person>>>) -> Box<Holder<Box<Person>>> { b.Value_mut().Age += 10; b }
fn Run() -> i32 {
    let mut b = Holder::new(person(30));
    b.Value_mut().Age += 1;
    b.Value_mut().Friend = Some(person(5));
    println!("{}", AgeIn(&b));
    b = Older(b);
    let first = b.Counted().Age;
    let sum = first + b.Counted().Friend.as_ref().unwrap().Age;
    println!("{}", sum);
    b.Set(person(7));
    b.Counted().Age *= 2;
    let mut nested = Holder::new(b);
    nested.Value_mut().Value_mut().Age += 1;
    let age = nested.Value().Value().Age + 1;
    nested.Value_mut().Set(person(age));
    println!("{}", nested.Value().Value().Age);
    println!("{}", nested.Value().Reads);
    return nested.Value().Value().Age;
}
fn main() { std::process::exit(Run()); }
